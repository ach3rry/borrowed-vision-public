using System;
using System.Collections;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Group9.MVD.Tests
{
    /// <summary>存档/设置容错定向验证（#15 评审要求）：有效存档往返、坏档不改状态、
    /// 坏设置降级、保存失败通知。存档走临时目录，不碰用户 persistentDataPath。</summary>
    public sealed class SaveLoadTests
    {
        static readonly string Folder = Path.Combine(Path.GetTempPath(), "BVSaveTest_" + Guid.NewGuid().ToString("N"));

        [UnityTest, Timeout(240000)]
        public IEnumerator SaveLoad_ValidRoundTrip_CorruptSafe_FailureNotifies()
        {
            yield return SceneManager.LoadSceneAsync("Town_MVD_V03");
            yield return null; yield return null;
            var game = UnityEngine.Object.FindAnyObjectByType<PrototypeGameManager>();
            Assert.IsNotNull(game);
            for (int i = 0; i < 10; i++) yield return null;
            game.ResetDemo();
            yield return Settle(1f);
            var experience = UnityEngine.Object.FindAnyObjectByType<ImmersiveExperience>();
            Assert.IsNotNull(experience);
            var sound = game.GetComponent<SpatialSoundscape>();

            string folder = Folder;
            if (Directory.Exists(folder)) Directory.Delete(folder, true);
            Directory.CreateDirectory(folder);
            string savePath = Path.Combine(folder, "save.json");

            // ① 有效往返：保存 → 改状态（开收音机）→ 读回 → 状态还原。
            experience.SaveTo(savePath);
            Assert.IsTrue(File.Exists(savePath), "存档未落盘");
            Vector3 posBefore = game.Player.transform.position;
            sound.SetRadio(true);
            experience.LoadFrom(savePath);
            yield return Settle(.5f);
            Assert.IsFalse(sound.RadioOn, "读档后收音机应回到保存时的关闭状态");
            Assert.Less(Vector3.Distance(posBefore, game.Player.transform.position), .05f, "读档后位置应还原");

            // ② 坏档：垃圾字节 → 拒绝且状态不变。
            string badPath = Path.Combine(folder, "bad.json");
            File.WriteAllText(badPath, "{ definitely not json");
            bool radioAt = sound.RadioOn;
            Vector3 posAt = game.Player.transform.position;
            Assert.Throws<InvalidDataException>(() => experience.LoadFrom(badPath), "垃圾文件应被 InvalidDataException 拒绝");
            Assert.AreEqual(radioAt, sound.RadioOn, "坏档不得改动收音机状态");
            Assert.Less(Vector3.Distance(posAt, game.Player.transform.position), .05f, "坏档不得移动玩家");

            // ③ 坏档变体：合法 JSON 但版本错 → 同样拒绝。
            File.WriteAllText(badPath, "{\"Version\":99}");
            Assert.Throws<InvalidDataException>(() => experience.LoadFrom(badPath));

            // ④ 设置读取降级（静态，#15）：不存在/垃圾/数值越界 → null（用默认值）；合法 → 采用。
            string optPath = Path.Combine(folder, "options.json");
            Assert.IsNull(ImmersiveExperience.TryLoadOptions(optPath), "不存在的设置文件应返回 null");
            File.WriteAllText(optPath, "garbage{{{");
            Assert.IsNull(ImmersiveExperience.TryLoadOptions(optPath), "损坏设置应返回 null");
            File.WriteAllText(optPath, "{\"Sensitivity\":9.0}");
            Assert.IsNull(ImmersiveExperience.TryLoadOptions(optPath), "越界设置应返回 null");
            string validJson = JsonUtility.ToJson(new ImmersiveOptions(), true);
            File.WriteAllText(optPath, validJson);
            Assert.IsNotNull(ImmersiveExperience.TryLoadOptions(optPath),
                "默认合法设置应被采用；画质档数=" + QualitySettings.names.Length + " JSON=" + validJson);

            // ⑤ 保存失败通知：目标路径是一个目录 → IOException → 通知而非崩溃。
            string blocked = Path.Combine(folder, "blocked");
            Directory.CreateDirectory(blocked);
            experience.SaveTo(blocked);
            Assert.IsTrue(game.Message != null && game.Message.Contains("保存失败"),
                "保存失败未通知，当前消息：" + game.Message);

            // ⑥ 原子写（#15 评审）：成功不留临时文件；目标只读 → 失败通知、旧档原样、.pending 清理；解锁后重存成功。
            experience.SaveTo(savePath);
            string goodJson = File.ReadAllText(savePath);
            Assert.IsFalse(File.Exists(savePath + ".pending"), "成功写入不应残留临时文件");
            File.SetAttributes(savePath, FileAttributes.ReadOnly);
            try
            {
                experience.SaveTo(savePath);
                Assert.IsTrue(game.Message != null && game.Message.Contains("保存失败"),
                    "只读目标未通知保存失败，当前消息：" + game.Message);
                Assert.AreEqual(goodJson, File.ReadAllText(savePath), "写入失败时旧档必须原样保留");
            }
            finally
            {
                File.SetAttributes(savePath, FileAttributes.Normal);
            }
            Assert.IsFalse(File.Exists(savePath + ".pending"), "写入失败后必须清理临时文件");
            experience.SaveTo(savePath);
            Assert.AreEqual(goodJson, File.ReadAllText(savePath), "解锁后重存应得到正确内容");

            // ⑦ 权限异常（#15 评审）：UnauthorizedAccessException 不是 IOException 子类。
            // 读档路径指向目录 → 精确抛 UnauthorizedAccessException 且状态不变；设置路径同目录 → null 降级。
            string loadBlocked = Path.Combine(folder, "load_blocked");
            Directory.CreateDirectory(loadBlocked);
            bool radioPerm = sound.RadioOn;
            Vector3 posPerm = game.Player.transform.position;
            Assert.Throws<UnauthorizedAccessException>(() => experience.LoadFrom(loadBlocked),
                "目录路径应精确触发 UnauthorizedAccessException（而非 IOException 子类）");
            Assert.AreEqual(radioPerm, sound.RadioOn, "权限异常不得改动收音机状态");
            Assert.Less(Vector3.Distance(posPerm, game.Player.transform.position), .05f, "权限异常不得移动玩家");
            Assert.IsNull(ImmersiveExperience.TryLoadOptions(loadBlocked), "设置路径指向目录/权限异常应降级为 null");

            Directory.Delete(folder, true);
        }

        static IEnumerator Settle(float seconds)
        {
            for (float t = 0f; t < seconds; t += Time.unscaledDeltaTime)
                yield return null;
        }
    }
}

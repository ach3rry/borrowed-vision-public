using System;
using System.IO;
using System.Text;
using System.Threading;
using UnityEngine;

namespace Group9.MVD
{
    /// <summary>存档读取/写入的结构化结果。Missing 与 Corrupt 必须分开：缺档是新游戏，坏档要提示恢复。</summary>
    public enum AlphaProgressStatus
    {
        Success,
        Missing,
        Corrupt,
        IOError,
        ValidationError
    }

    /// <summary>
    /// 正式图（Town）上 α 进度的独立存档文件。LayoutB 没有 ImmersiveExperience，
    /// 会话状态由它自己落盘。内容就是 AlphaPuzzleState（JsonUtility），与 ImmersiveSave.Alpha
    /// 是同一结构，将来并入主存档不需要转换。测试必须先把 Path 指到临时目录，不得读写玩家真实存档。
    /// </summary>
    public static class AlphaProgressFile
    {
        public static string Path { get; set; } = System.IO.Path.Combine(Application.persistentDataPath, "alpha_progress.json");

        public static bool Exists => File.Exists(Path);
        public const int ManualSlotCount = 4;

        /// <summary>同目录下的上一份有效存档。写档时只有旧档通过校验才用它做备份，坏档不会覆盖最后一份好档。</summary>
        public static string BackupOf(string path) => path + ".bak";

        static string SlotPath(int slot)
        {
            if (slot < 1 || slot > ManualSlotCount) throw new ArgumentOutOfRangeException(nameof(slot));
            return System.IO.Path.Combine(System.IO.Path.GetDirectoryName(Path) ?? "",
                System.IO.Path.GetFileNameWithoutExtension(Path) + ".slot-" + slot + ".json");
        }

        public static bool HasSlot(int slot) => File.Exists(SlotPath(slot));
        public static DateTime SlotTime(int slot) => File.GetLastWriteTime(SlotPath(slot));
        public static AlphaPuzzleState LoadSlot(int slot) => LoadSlot(slot, out _);
        public static AlphaPuzzleState LoadSlot(int slot, out AlphaProgressStatus status) => Read(SlotPath(slot), out status);
        public static bool SaveSlot(int slot, AlphaPuzzleState state) => SaveSlot(slot, state, out _);
        public static bool SaveSlot(int slot, AlphaPuzzleState state, out AlphaProgressStatus status) =>
            Write(SlotPath(slot), state, out status);

        /// <summary>读取并通过校验的进度；不存在或损坏返回 null，坏数据不进入运行时。</summary>
        public static AlphaPuzzleState Load() => Load(out _);

        public static AlphaPuzzleState Load(out AlphaProgressStatus status) => Read(Path, out status);

        /// <summary>读取上一份有效备份（用于坏档恢复提示）；没有备份返回 null/Missing。</summary>
        public static AlphaPuzzleState LoadBackup(out AlphaProgressStatus status) => Read(BackupOf(Path), out status);

        static AlphaPuzzleState Read(string path, out AlphaProgressStatus status) => Read(path, out status, false);

        static AlphaPuzzleState Read(string path, out AlphaProgressStatus status, bool quiet)
        {
            status = AlphaProgressStatus.Missing;
            try
            {
                using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete);
                using var reader = new StreamReader(stream, Encoding.UTF8, true);
                var text = reader.ReadToEnd();
                AlphaPuzzleState state;
                try { state = JsonUtility.FromJson<AlphaPuzzleState>(text); }
                catch (ArgumentException parse)
                {
                    status = AlphaProgressStatus.Corrupt;
                    if (!quiet) Debug.LogWarning("α 进度存档不是合法 JSON，按坏档处理：" + parse.Message);
                    return null;
                }
                if (state == null)
                {
                    status = AlphaProgressStatus.Corrupt;
                    if (!quiet) Debug.LogWarning("α 进度存档为空，按坏档处理。");
                    return null;
                }
                if (!state.Validate())
                {
                    status = AlphaProgressStatus.ValidationError;
                    if (!quiet) Debug.LogWarning("α 进度存档校验失败，不进入运行时。");
                    return null;
                }
                status = AlphaProgressStatus.Success;
                return state;
            }
            catch (Exception error) when (error is FileNotFoundException or DirectoryNotFoundException)
            {
                status = AlphaProgressStatus.Missing;
                return null;
            }
            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException ||
                                          error is NotSupportedException || error is System.Security.SecurityException)
            {
                status = AlphaProgressStatus.IOError;
                if (!quiet) Debug.LogWarning("α 进度存档读取失败（I/O）：" + error.Message);
                return null;
            }
        }

        /// <summary>写盘；失败只记日志并返回 false，不打断游玩。需要区分失败原因时用重载。</summary>
        public static bool Save(AlphaPuzzleState state) => Save(state, out _);

        public static bool Save(AlphaPuzzleState state, out AlphaProgressStatus status) => Write(Path, state, out status);

        /// <summary>
        /// 单事务写档：先校验内存状态，再写同目录唯一临时文件并 Flush(true)，
        /// 最后同卷替换正式文件；旧档有效时保留一份 .bak。
        /// 清理临时文件失败只记日志，不覆盖主操作结果。共享冲突只做短重试，避免长时间卡主线程。
        /// </summary>
        static bool Write(string path, AlphaPuzzleState state, out AlphaProgressStatus status)
        {
            status = AlphaProgressStatus.ValidationError;
            if (state == null || !state.Validate()) return false;
            string folder = System.IO.Path.GetDirectoryName(path);
            string pending = path + "." + Guid.NewGuid().ToString("N") + ".writing";
            try
            {
                if (!string.IsNullOrEmpty(folder)) Directory.CreateDirectory(folder);
                var json = JsonUtility.ToJson(state);
                using (var stream = new FileStream(pending, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                using (var writer = new StreamWriter(stream, new UTF8Encoding(false)))
                {
                    writer.Write(json);
                    writer.Flush();
                    stream.Flush(true);
                }
                bool committed = false;
                for (int attempt = 0; attempt < 3; attempt++)
                {
                    try
                    {
                        if (File.Exists(path))
                        {
                            // 只有当前正式档仍能通过校验时才把它换成 .bak；
                            // 坏档用 null 备份参数替换，保住更早的最后一份有效备份。
                            bool previousValid = Read(path, out var previousStatus, true) != null;
                            if (previousStatus == AlphaProgressStatus.IOError)
                                throw new IOException("无法校验现有存档，已保留原文件。");
                            File.Replace(pending, path, previousValid ? BackupOf(path) : null);
                        }
                        else File.Move(pending, path);
                        committed = true;
                        break;
                    }
                    catch (IOException error) when (attempt < 2 && (error.HResult & 0xffff) is 32 or 33 or 1175)
                    {
                        // 共享冲突：12ms 内三次总计 36ms 上限，避免主线程长时间停住。
                        Thread.Sleep(12);
                    }
                }
                if (!committed)
                {
                    status = AlphaProgressStatus.IOError;
                    Debug.LogError("α 进度保存失败：正式文件被占用，临时文件已清理。");
                    return false;
                }
                status = AlphaProgressStatus.Success;
                return true;
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException or NotSupportedException or System.Security.SecurityException)
            {
                status = AlphaProgressStatus.IOError;
                Debug.LogError("α 进度保存失败：" + error.Message);
                return false;
            }
            finally
            {
                try
                {
                    if (File.Exists(pending)) File.Delete(pending);
                }
                catch (Exception cleanup) when (cleanup is IOException or UnauthorizedAccessException or System.Security.SecurityException)
                {
                    // 清理异常单独记录：不能把它抛出去覆盖真正的保存结果。
                    Debug.LogWarning("α 进度临时文件清理失败（不影响本次保存结果）：" + cleanup.Message);
                }
            }
        }

        /// <summary>显式新游戏才删档；.bak 保留，坏档时仍可人工恢复。</summary>
        public static void Delete()
        {
            if (Exists) File.Delete(Path);
        }
    }
}

using System;
using System.IO;
using NUnit.Framework;
using UnityEngine;

namespace Group9.MVD.Tests
{
    // 即使场景测试没有单独指定存档，Town 的剧情自动保存也只写本次测试目录。
    [SetUpFixture]
    public sealed class IsolatedProgressFiles
    {
        string previous;

        [OneTimeSetUp]
        public void Begin()
        {
            previous = AlphaProgressFile.Path;
            var folder = Path.GetFullPath(Path.Combine(Application.dataPath, "../Logs/Tests", Guid.NewGuid().ToString("N")));
            Directory.CreateDirectory(folder);
            AlphaProgressFile.Path = Path.Combine(folder, "progress.json");
            Debug.Log("[PlayTests] 存档目录 " + folder);
        }

        [OneTimeTearDown]
        public void End()
        {
            AlphaPuzzleRuntime.ResetSession();
            AlphaProgressFile.Path = previous;
        }
    }
}

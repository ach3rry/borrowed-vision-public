using System.IO;
using System.Linq;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Group9.MVD.Editor
{
    public static class ImmersiveBuildAudit
    {
        public static void Export()
        {
            var report=BuildReport.GetLatestReport();
            if(report==null)throw new System.InvalidOperationException("没有实际构建报告。");
            File.WriteAllLines("Documentation/Immersion/BuildMessages.txt",report.steps.SelectMany(step=>step.messages)
                .Where(message=>message.type==LogType.Warning||message.type==LogType.Error)
                .Select(message=>message.type+": "+message.content));
            Debug.Log("IMMERSION_BUILD_AUDIT: "+report.summary.result+"; errors="+report.summary.totalErrors+"; warnings="+report.summary.totalWarnings);
        }
    }
}

using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;

namespace UnitySlotTower.Editor.Build
{
    /// <summary>
    /// ビルドの出力先の `Licenses` に、同梱が必要なライセンス本文を写す（spec 036 FR-006）。元のファイルがなければビルドを失敗にする。
    /// </summary>
    internal sealed class LicenseFilesBuildStep : IPostprocessBuildWithReport
    {
        // LiberationSans は画面では使っていないが、TextMesh Pro の Resources にあるのでビルドに入る。
        internal static readonly string[] Sources =
        {
            "Assets/UnitySlotTower/Art/Fonts/BarlowSemiCondensed-OFL.txt",
            "Assets/UnitySlotTower/Art/Fonts/NotoSansJP-OFL.txt",
            "Assets/TextMesh Pro/Fonts/LiberationSans - OFL.txt",
            "Assets/UnitySlotTower/Art/Ui/Hud/GameIcons-CREDITS.txt",
        };

        public int callbackOrder => 0;

        public void OnPostprocessBuild(BuildReport report)
        {
            if (report.summary.platformGroup != BuildTargetGroup.Standalone) return;

            var folder = Path.Combine(Path.GetDirectoryName(report.summary.outputPath), "Licenses");
            Directory.CreateDirectory(folder);
            foreach (var source in Sources)
            {
                if (!File.Exists(source)) throw new BuildFailedException($"ライセンス本文がない: {source}");
                File.Copy(source, Path.Combine(folder, Path.GetFileName(source)), true);
            }
        }
    }
}

using UnityEditor;
using UnityEditor.Build.Profile;
using UnityEditor.Build.Reporting;
using UnityEngine;


// Web builds of the simulations, straight into the site (one folder per simulation, next to its page):
//   Gyroscope → Build web version, Foucault → Build web version, Stirling → Build web version,
//   Combustion → Build web version, Bucket → Build web version, Motor → Build web version,
//   Galton → Build web version, Dipole → Build web version, Cradle → Build web version, Ginix → Build web version,
//   Cloud → Build web version, ThinFilm → Build web version   (menu)
//   Unity -batchmode -nographics -projectPath unity-simulations -executeMethod SimBuild.BuildGyroscopeFromCommandLine -logFile build.log
//   (SimBuild.BuildFoucaultFromCommandLine, SimBuild.BuildStirlingFromCommandLine, SimBuild.BuildCombustionFromCommandLine,
//   SimBuild.BuildBucketFromCommandLine, SimBuild.BuildMotorFromCommandLine, SimBuild.BuildGaltonFromCommandLine,
//   SimBuild.BuildDipoleFromCommandLine, SimBuild.BuildCradleFromCommandLine, SimBuild.BuildGinixFromCommandLine,
//   SimBuild.BuildCloudFromCommandLine, SimBuild.BuildThinFilmFromCommandLine likewise)
// Output ../<name>/sim/ (the folder name gives sim.loader.js, sim.data.unityweb, …, which the page loads). The
// profile sets gzip with decompression fallback: GitHub Pages sends no Content-Encoding. Exits with 0 on success.
public static class SimBuild {
    private const string GyroscopeProfile = "Assets/Settings/Build Profiles/Web - Gyroscope - Release.asset";
    private const string GyroscopeOutput = "../gyroscope/sim";
    private const string FoucaultProfile = "Assets/Settings/Build Profiles/Web - Foucault - Release.asset";
    private const string FoucaultOutput = "../foucault/sim";
    private const string StirlingProfile = "Assets/Settings/Build Profiles/Web - Stirling - Release.asset";
    private const string StirlingOutput = "../stirling/sim";
    private const string CombustionProfile = "Assets/Settings/Build Profiles/Web - Combustion - Release.asset";
    private const string CombustionOutput = "../combustion/sim";
    private const string BucketProfile = "Assets/Settings/Build Profiles/Web - Bucket - Release.asset";
    private const string BucketOutput = "../bucket/sim";
    private const string MotorProfile = "Assets/Settings/Build Profiles/Web - Motor - Release.asset";
    private const string MotorOutput = "../motor/sim";
    private const string GaltonProfile = "Assets/Settings/Build Profiles/Web - Galton - Release.asset";
    private const string GaltonOutput = "../galton/sim";
    private const string DipoleProfile = "Assets/Settings/Build Profiles/Web - Dipole - Release.asset";
    private const string DipoleOutput = "../dipole/sim";
    private const string CradleProfile = "Assets/Settings/Build Profiles/Web - Cradle - Release.asset";
    private const string CradleOutput = "../cradle/sim";
    private const string GinixProfile = "Assets/Settings/Build Profiles/Web - Ginix - Release.asset";
    private const string GinixOutput = "../ginix/sim";
    private const string CloudProfile = "Assets/Settings/Build Profiles/Web - Cloud - Release.asset";
    private const string CloudOutput = "../cloud-chamber/sim";
    private const string ThinFilmProfile = "Assets/Settings/Build Profiles/Web - ThinFilm - Release.asset";
    private const string ThinFilmOutput = "../thin-films/sim";


    [MenuItem("Gyroscope/Build web version")]
    public static void BuildGyroscopeFromMenu() => Build(GyroscopeProfile, GyroscopeOutput);

    public static void BuildGyroscopeFromCommandLine() {
        EditorApplication.Exit(Build(GyroscopeProfile, GyroscopeOutput) ? 0 : 1);
    }

    [MenuItem("Foucault/Build web version")]
    public static void BuildFoucaultFromMenu() => Build(FoucaultProfile, FoucaultOutput);

    public static void BuildFoucaultFromCommandLine() {
        EditorApplication.Exit(Build(FoucaultProfile, FoucaultOutput) ? 0 : 1);
    }

    [MenuItem("Stirling/Build web version")]
    public static void BuildStirlingFromMenu() => Build(StirlingProfile, StirlingOutput);

    public static void BuildStirlingFromCommandLine() {
        EditorApplication.Exit(Build(StirlingProfile, StirlingOutput) ? 0 : 1);
    }

    [MenuItem("Combustion/Build web version")]
    public static void BuildCombustionFromMenu() => Build(CombustionProfile, CombustionOutput);

    public static void BuildCombustionFromCommandLine() {
        EditorApplication.Exit(Build(CombustionProfile, CombustionOutput) ? 0 : 1);
    }

    [MenuItem("Bucket/Build web version")]
    public static void BuildBucketFromMenu() => Build(BucketProfile, BucketOutput);

    public static void BuildBucketFromCommandLine() {
        EditorApplication.Exit(Build(BucketProfile, BucketOutput) ? 0 : 1);
    }

    [MenuItem("Motor/Build web version")]
    public static void BuildMotorFromMenu() => Build(MotorProfile, MotorOutput);

    public static void BuildMotorFromCommandLine() {
        EditorApplication.Exit(Build(MotorProfile, MotorOutput) ? 0 : 1);
    }

    [MenuItem("Galton/Build web version")]
    public static void BuildGaltonFromMenu() => Build(GaltonProfile, GaltonOutput);

    public static void BuildGaltonFromCommandLine() {
        EditorApplication.Exit(Build(GaltonProfile, GaltonOutput) ? 0 : 1);
    }

    [MenuItem("Dipole/Build web version")]
    public static void BuildDipoleFromMenu() => Build(DipoleProfile, DipoleOutput);

    public static void BuildDipoleFromCommandLine() {
        EditorApplication.Exit(Build(DipoleProfile, DipoleOutput) ? 0 : 1);
    }

    [MenuItem("Cradle/Build web version")]
    public static void BuildCradleFromMenu() => Build(CradleProfile, CradleOutput);

    public static void BuildCradleFromCommandLine() {
        EditorApplication.Exit(Build(CradleProfile, CradleOutput) ? 0 : 1);
    }

    [MenuItem("Ginix/Build web version")]
    public static void BuildGinixFromMenu() => Build(GinixProfile, GinixOutput);

    public static void BuildGinixFromCommandLine() {
        EditorApplication.Exit(Build(GinixProfile, GinixOutput) ? 0 : 1);
    }

    [MenuItem("Cloud/Build web version")]
    public static void BuildCloudFromMenu() => Build(CloudProfile, CloudOutput);

    public static void BuildCloudFromCommandLine() {
        EditorApplication.Exit(Build(CloudProfile, CloudOutput) ? 0 : 1);
    }

    [MenuItem("ThinFilm/Build web version")]
    public static void BuildThinFilmFromMenu() => Build(ThinFilmProfile, ThinFilmOutput);

    public static void BuildThinFilmFromCommandLine() {
        EditorApplication.Exit(Build(ThinFilmProfile, ThinFilmOutput) ? 0 : 1);
    }


    private static bool Build(string profilePath, string outputPath) {
        var profile = AssetDatabase.LoadAssetAtPath<BuildProfile>(profilePath);
        if (profile == null) {
            Debug.LogError($"SimBuild: build profile not found: {profilePath}");
            return false;
        }
        BuildProfile.SetActiveBuildProfile(profile);
        BuildReport report = BuildPipeline.BuildPlayer(new BuildPlayerWithProfileOptions {
            buildProfile = profile,
            locationPathName = outputPath,
            options = BuildOptions.None,
        });
        BuildSummary summary = report.summary;
        Debug.Log($"SimBuild: {summary.result}, {summary.totalErrors} errors, {summary.totalSize / (1024 * 1024)} MB, " +
                  $"{summary.totalTime.TotalMinutes:0.0} min → {outputPath}");
        return summary.result == BuildResult.Succeeded;
    }
}

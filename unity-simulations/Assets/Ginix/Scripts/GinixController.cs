using System;
using System.Collections.Generic;
using System.Diagnostics;
using UnityEngine;
using Debug = UnityEngine.Debug;


public enum GinixTab { Lattice, Object, Both, Carpet, Fresnel }               // Fresnel: the bench (GinixBench), not the endstation


// The page's settings for the lattice, the object and the carpet (partial JSON overwrites them; lengths in metres).
[Serializable]
public class GinixLatticeSettings {
    public bool on = true;
    public double z = 0.009071;
    public string material = "Si";
    public double period = 10e-6, duty = 1.0 / 3, thickness = 8.5e-6;
    public bool inverse = false;
}

[Serializable]
public class GinixObjectSettings {
    public bool on = true;
    public double z = 0.150;
    public string image = "tiger";                                              // "tiger" | "custom" (the viewer's upload)
    public string material = "Ta";                                              // a key of the table, or "custom"
    public double delta = 1e-6, beta = 1e-8;                                    // the custom material's (Carlo, 2026-12-11)
    public double thickness = 2e-6, width = 1e-3;
    public bool invert = false;
}

[Serializable]
public class GinixCarpetSettings {
    public string mode = "object";                                              // "object" (Objekt wandert) | "lattice"
    public string at = "object";                                                // the lattice scan's fixed plane: "object" | "detector"
    public double from = 1.733, to = 5.2;                                       // the scanned interval, m
}


// The experiment's state and its computation (ginix_plan.md §3). Nothing moves in time here: the images are computed
// when something changes, not per frame. While a slider is held (SetDragging) a coarse preview is computed at once;
// otherwise the full grid runs as a stepped job, a slice of work per frame within a time budget (WebGL has no
// threads), and a newer change restarts it (the newest wins, as the carpet app coalesces). The monitors, the parameter
// screen and the apparatus read the results; the stages glide to their new places on their own (GinixApparatus).
public class GinixController : MonoBehaviour {
    public const int FullGrid = 1024, PreviewGrid = 256;
    public const int CarpetColumns = 384, CarpetRows = 512, PreviewColumns = 96, PreviewRows = 256;
    public const int StripFull = 512, StripPreview = 256;
    public const double LatticeMin = 0.002, LatticeMax = 2.5, ObjectMin = 0.005, ObjectMax = 4.5;
    public const double DetectorMin = GinixSetup.RealDetectorZ - 0.1, DetectorMax = GinixSetup.RealDetectorZ + 0.1;
    public const double OrderGap = 1.05;                                        // the object at least 5 % behind the lattice

    [SerializeField] private GinixMonitors monitors;
    [SerializeField] private GinixParameterScreen parameterScreen;
    [SerializeField] private TextAsset tigerBytes;                              // 1024² grey bytes, row 0 at the top
    [SerializeField] private float budgetMs = 18f;                              // computing time per frame

    public GinixTab Tab { get; private set; } = GinixTab.Both;
    public double EnergyKeV { get; private set; } = 8;
    public bool Waveguide { get; private set; }
    public double SourceFwhm { get; private set; } = GinixSetup.KbFocusFwhm;
    public double DetectorZ { get; private set; } = GinixSetup.RealDetectorZ;
    public GinixLatticeSettings Lattice { get; } = new GinixLatticeSettings();
    public GinixObjectSettings Object { get; } = new GinixObjectSettings();
    public GinixCarpetSettings Carpet { get; } = new GinixCarpetSettings();
    public string ObjectMonitor { get; private set; } = "intensity";            // "intensity" | "phase"
    public bool Dragging { get; private set; }
    public int Run { get; private set; }

    public GinixImage Tiger { get; private set; }
    public GinixImage Custom { get; private set; }
    public GinixImage Image => Object.image == "custom" && Custom != null ? Custom : Tiger;
    public int ImageVersion { get; private set; }                               // +1 when the object's picture changes

    // the results on the monitors
    public GinixHologramResult Hologram { get; private set; }
    public GinixCarpetResult CarpetResult { get; private set; }
    public float[] Strip { get; private set; }
    public int StripSize { get; private set; }
    public GinixGeometry Geometry { get; private set; }
    public GinixSetup Shown { get; private set; }                               // the setup of what the monitors show
    public bool Computing => Tab == GinixTab.Fresnel ? false
        : Tab == GinixTab.Carpet ? carpetJob != null || carpetDirty || stripDirty : holoJob != null || holoDirty;
    public bool Preview { get; private set; }
    public double ComputeMs { get; private set; }
    public int Results { get; private set; }                                    // +1 per finished computation (the bridge posts then)

    private IEnumerator<int> holoJob, carpetJob;
    private GinixHologramResult holoPending;
    private GinixCarpetResult carpetPending;
    private GinixSetup holoSetup, carpetSetup;
    private bool holoDirty = true, carpetDirty = true, stripDirty = true;
    private bool fullAfterDrag;
    private readonly Stopwatch watch = new Stopwatch();
    private double jobMs;


    void Awake() {
        Tiger = tigerBytes != null && tigerBytes.bytes.Length == 1024 * 1024
            ? new GinixImage(1024, tigerBytes.bytes) : GinixImage.Uniform(64, 255);
    }


    // ---- settings (the bridge) ----

    public void SetTab(GinixTab tab) {
        Tab = tab;
        Changed(true);
    }

    public void SetEnergy(double keV) {
        EnergyKeV = Math.Max(GinixMaterials.MinKeV, Math.Min(GinixMaterials.MaxKeV, keV));
        Changed(true);
    }

    public void SetSource(bool waveguide, double fwhm = 0) {
        Waveguide = waveguide;
        SourceFwhm = fwhm > 0 ? fwhm : waveguide ? GinixSetup.WaveguideFwhm : GinixSetup.KbFocusFwhm;
        Changed(true);
    }

    public void SetDetectorZ(double z) {
        DetectorZ = Math.Max(DetectorMin, Math.Min(DetectorMax, z));
        Changed(true);
    }

    // after the page's partial JSON changed Lattice, Object or Carpet: keep the order and the ranges
    public void SettingsChanged(bool scannedOnly = false) {
        Lattice.z = Math.Max(LatticeMin, Math.Min(LatticeMax, Lattice.z));
        Object.z = Math.Max(ObjectMin, Math.Min(ObjectMax, Object.z));
        // one order only (plan §3): the lattice upstream of the object plane, wherever both are looked at
        bool ordered = Lattice.on && (Tab == GinixTab.Lattice || Tab == GinixTab.Both);
        if (ordered && Lattice.z * OrderGap > Object.z) {
            Object.z = Math.Min(ObjectMax, Lattice.z * OrderGap);
            Lattice.z = Math.Min(Lattice.z, Object.z / OrderGap);
        }
        if (Tab == GinixTab.Carpet && Carpet.mode != "lattice" && Object.z < Lattice.z * OrderGap) {
            Object.z = Math.Min(ObjectMax, Lattice.z * OrderGap);
        }
        Lattice.duty = Math.Max(0.05, Math.Min(0.95, Lattice.duty));
        Lattice.period = Math.Max(1e-6, Math.Min(100e-6, Lattice.period));
        Lattice.thickness = Math.Max(0, Lattice.thickness);
        Object.thickness = Math.Max(0, Object.thickness);
        Object.delta = Math.Max(0, Math.Min(1e-2, Object.delta));
        Object.beta = Math.Max(0, Math.Min(1e-2, Object.beta));
        Object.width = Math.Max(10e-6, Object.width);
        Carpet.to = Math.Min(Carpet.to, DetectorZ * 0.999);
        Changed(!scannedOnly);
    }

    public void SetObjectMonitor(string mode) {
        ObjectMonitor = mode == "phase" ? "phase" : "intensity";
        if (monitors != null) monitors.Refresh();
    }

    public void SetCustomImage(GinixImage image) {
        Custom = image;
        ImageVersion++;
        if (Object.image == "custom") Changed(true);
    }

    public void NotifyImageChoice() {
        ImageVersion++;
        Changed(true);
    }

    public void SetDragging(bool on) {
        if (Dragging && !on) fullAfterDrag = true;
        Dragging = on;
    }

    public void NewRun() => Run++;

    // the scanned element moved (carpet tab: only the marker and the strip), or anything else (everything)
    private void Changed(bool all) {
        if (Tab == GinixTab.Carpet) {
            if (all) carpetDirty = true;
            stripDirty = true;
        } else {
            holoDirty = true;
        }
    }


    public GinixSetup BuildSetup() {
        return new GinixSetup {
            EnergyKeV = EnergyKeV, Waveguide = Waveguide, SourceFwhm = SourceFwhm, DetectorZ = DetectorZ,
            LatticeOn = Lattice.on, LatticeZ = Lattice.z, LatticeMaterial = Lattice.material, Period = Lattice.period,
            Duty = Lattice.duty, LatticeThickness = Lattice.thickness, Inverse = Lattice.inverse,
            ObjectOn = Object.on && Tab != GinixTab.Carpet, ObjectZ = Object.z, ObjectMaterial = Object.material,
            ObjectDelta = Object.delta, ObjectBeta = Object.beta,
            ObjectThickness = Object.thickness, ObjectWidth = Object.width, Invert = Object.invert, Image = Image,
        };
    }

    // the carpet tab: the scanned element's position and the fixed plane
    public double ScannedPosition => Carpet.mode == "lattice" ? Lattice.z : Object.z;
    public double CarpetPlane => Carpet.mode == "lattice" && Carpet.at == "detector" ? DetectorZ : Object.z;


    // ---- the computation ----

    void Update() {
        if (Tab == GinixTab.Fresnel) return;                                    // the bench computes its own pictures
        if (Tab == GinixTab.Carpet) UpdateCarpet(); else UpdateHologram();
    }

    private void UpdateHologram() {
        if (holoDirty && Dragging) {
            holoDirty = false;
            holoJob = null;
            watch.Restart();
            GinixSetup s = BuildSetup();
            GinixHologramResult r = GinixHologram.Compute(s, PreviewGrid);
            PublishHologram(s, r, true, watch.Elapsed.TotalMilliseconds);
            fullAfterDrag = true;
            return;
        }
        if (holoDirty || (fullAfterDrag && !Dragging)) {
            holoDirty = false;
            fullAfterDrag = false;
            holoSetup = BuildSetup();
            holoPending = new GinixHologramResult();
            holoJob = GinixHologram.Steps(holoSetup, FullGrid, holoPending).GetEnumerator();
            jobMs = 0;
        }
        if (holoJob != null && RunJob(holoJob)) {
            holoJob = null;
            PublishHologram(holoSetup, holoPending, false, jobMs);
        }
    }

    private void UpdateCarpet() {
        if ((carpetDirty || stripDirty) && Dragging) {
            watch.Restart();
            GinixSetup s = BuildSetup();
            if (carpetDirty) {
                carpetDirty = false;
                carpetJob = null;
                CarpetResult = GinixCarpet.Compute(s, Carpet.mode, Carpet.at, Carpet.from, Carpet.to, PreviewColumns, PreviewRows);
            }
            stripDirty = false;
            ComputeStrip(s, StripPreview);
            Shown = s;
            Geometry = new GinixGeometry(s);
            Preview = true;
            ComputeMs = watch.Elapsed.TotalMilliseconds;
            Publish();
            fullAfterDrag = true;
            return;
        }
        if (fullAfterDrag && !Dragging) {
            fullAfterDrag = false;
            carpetDirty = stripDirty = true;
        }
        if (stripDirty && !Dragging) {
            stripDirty = false;
            GinixSetup s = BuildSetup();
            ComputeStrip(s, StripFull);
            Shown = s;
            Geometry = new GinixGeometry(s);
            if (!carpetDirty && carpetJob == null) {
                Preview = false;
                Publish();
            }
        }
        if (carpetDirty) {
            carpetDirty = false;
            carpetSetup = BuildSetup();
            carpetPending = new GinixCarpetResult();
            carpetJob = GinixCarpet.Steps(carpetSetup, Carpet.mode, Carpet.at, Carpet.from, Carpet.to, CarpetColumns, CarpetRows, carpetPending).GetEnumerator();
            jobMs = 0;
        }
        if (carpetJob != null && RunJob(carpetJob)) {
            carpetJob = null;
            CarpetResult = carpetPending;
            Shown = carpetSetup;
            Geometry = new GinixGeometry(carpetSetup);
            Preview = false;
            ComputeMs = jobMs;
            Publish();
        }
    }

    // the lattice's pattern over the strip at the marked position, at the carpet's plane
    private void ComputeStrip(GinixSetup s, int n) {
        double plane = Carpet.mode == "lattice" ? CarpetPlane : Object.z;
        Strip = GinixCarpet.StripImage(s, Lattice.z, plane, n);
        StripSize = n;
    }

    // a slice of work within the budget; true when the job is done
    private bool RunJob(IEnumerator<int> job) {
        watch.Restart();
        try {
            while (watch.Elapsed.TotalMilliseconds < budgetMs) {
                if (!job.MoveNext()) {
                    jobMs += watch.Elapsed.TotalMilliseconds;
                    return true;
                }
            }
        } catch (Exception e) {
            Debug.LogException(e);
            return true;
        }
        jobMs += watch.Elapsed.TotalMilliseconds;
        return false;
    }

    private void PublishHologram(GinixSetup s, GinixHologramResult r, bool preview, double ms) {
        if (r.ObjectIntensity == null) return;
        Hologram = r;
        Shown = s;
        Geometry = r.Geometry;
        Preview = preview;
        ComputeMs = ms;
        Publish();
    }

    private void Publish() {
        Results++;
        if (monitors != null) monitors.Refresh();
        if (parameterScreen != null) parameterScreen.Refresh();
    }
}

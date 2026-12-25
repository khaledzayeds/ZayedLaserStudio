using System;
using System.Collections.Generic;
using SolidWorks.Interop.sldworks;
using SolidWorks.Interop.swconst;
using ZayedLaser.Geometry;

namespace ZayedLaserStudio.Core.Hosting
{
    /// <summary>
    /// The only place the flat/bent workflow touches the SolidWorks API. Everything here is a
    /// thin, defensive wrapper: null checks, return codes, and one clear reason string per
    /// failure, so the planner above can report what actually went wrong instead of a COM
    /// exception.
    ///
    /// API calls marked UNVERIFIED in README_SETUP.md are the ones I could not confirm against a
    /// real SolidWorks 2024 install from here.
    /// </summary>
    public sealed class SwHingeHost : IHingeHost
    {
        private readonly ISldWorks _swApp;
        private readonly IModelDoc2 _doc;
        private readonly Action<string> _log;
        private string _lastSketchName;

        public SwHingeHost(ISldWorks swApp, IModelDoc2 doc, Action<string> log = null)
        {
            _swApp = swApp;
            _doc = doc;
            _log = log;
        }

        public void Log(string message)
        {
            if (_log != null) _log(message);
        }

        public bool EnsureConfiguration(string name, string description)
        {
            if (_doc == null || string.IsNullOrEmpty(name)) return false;

            try
            {
                object[] names = _doc.GetConfigurationNames() as object[];
                if (names != null)
                {
                    foreach (object existing in names)
                    {
                        if (string.Equals(existing?.ToString(), name, StringComparison.OrdinalIgnoreCase))
                            return true;
                    }
                }

                IConfigurationManager manager = _doc.ConfigurationManager;
                if (manager == null) return false;

                IConfiguration configuration = manager.AddConfiguration2(name, description, "", 0, "", "", true);
                return configuration != null;
            }
            catch (Exception ex)
            {
                Log("EnsureConfiguration(" + name + ") فشل: " + ex.Message);
                return false;
            }
        }

        public bool ActivateConfiguration(string name)
        {
            try
            {
                return _doc != null && _doc.ShowConfiguration2(name);
            }
            catch (Exception ex)
            {
                Log("ShowConfiguration2(" + name + ") فشل: " + ex.Message);
                return false;
            }
        }

        public bool Rebuild()
        {
            try
            {
                return _doc != null && _doc.EditRebuild3();
            }
            catch (Exception ex)
            {
                Log("Rebuild فشل: " + ex.Message);
                return false;
            }
        }

        public bool CreateCutSketch(string sketchName, IList<CutPath> paths)
        {
            if (_doc == null || paths == null || paths.Count == 0) return false;

            try
            {
                ISketchManager sketchManager = _doc.SketchManager;
                if (sketchManager == null) return false;

                if (!EnsurePlaneSelected()) return false;

                sketchManager.InsertSketch(true);

                ISketch sketch = sketchManager.ActiveSketch;
                if (sketch == null) return false;

                const double mmToMeters = 0.001;

                foreach (CutPath path in paths)
                {
                    List<Vec2> points = path.Points;
                    for (int i = 1; i < points.Count; i++)
                    {
                        sketchManager.CreateLine(
                            points[i - 1].X * mmToMeters, points[i - 1].Y * mmToMeters, 0.0,
                            points[i].X * mmToMeters, points[i].Y * mmToMeters, 0.0);
                    }

                    // A closed path (a real outline rather than a hinge slot) needs its last
                    // segment back to the first point; hinge slots are open by design.
                    if (path.IsClosed && points.Count > 2)
                    {
                        sketchManager.CreateLine(
                            points[points.Count - 1].X * mmToMeters, points[points.Count - 1].Y * mmToMeters, 0.0,
                            points[0].X * mmToMeters, points[0].Y * mmToMeters, 0.0);
                    }
                }

                sketchManager.InsertSketch(true); // close the sketch

                // Rename through the feature tree: the sketch feature is whatever was added last.
                try
                {
                    IFeature last = _doc.Extension?.GetLastFeatureAdded() as IFeature;
                    if (last != null) last.Name = sketchName;
                }
                catch { }
                _lastSketchName = sketchName;

                return true;
            }
            catch (Exception ex)
            {
                Log("CreateCutSketch فشل: " + ex.Message);
                return false;
            }
        }

        private bool EnsurePlaneSelected()
        {
            try
            {
                ISelectionMgr selection = _doc.SelectionManager as ISelectionMgr;
                if (selection != null && selection.GetSelectedObjectCount2(-1) > 0)
                    return true;

                // Nothing selected: fall back to the standard Front Plane so the tool works
                // without the user pre-selecting anything.
                IModelDocExtension extension = _doc.Extension;
                return extension != null &&
                       extension.SelectByID2("Front Plane", "PLANE", 0, 0, 0, false, 0, null, 0);
            }
            catch (Exception ex)
            {
                Log("اختيار المستوى فشل: " + ex.Message);
                return false;
            }
        }

        public string CreateThinCut(string featureName, double kerfMm)
        {
            if (_doc == null) return null;

            try
            {
                // Make sure the sketch we just drew is the selected object.
                IModelDocExtension extension = _doc.Extension;
                if (extension != null && !string.IsNullOrEmpty(_lastSketchName))
                {
                    _doc.ClearSelection2(true);
                    extension.SelectByID2(_lastSketchName, "SKETCH", 0, 0, 0, false, 0, null, 0);
                }

                double kerfMeters = Math.Max(0.00005, kerfMm / 1000.0);

                IFeature cut = _doc.FeatureManager.FeatureCutThin2(
                    true, false, false,
                    (int)swEndConditions_e.swEndCondThroughAll,
                    (int)swEndConditions_e.swEndCondThroughAll,
                    0.01, 0.01,
                    false, false, false, false,
                    0.0, 0.0,
                    false, false, false, false,
                    kerfMeters, 0.0, 0.0,
                    2, // mid-plane
                    0, false, 0.0,
                    true, true,
                    (int)swStartConditions_e.swStartSketchPlane,
                    0.0, false);

                if (cut == null) return null;

                try { cut.Name = featureName; } catch { }
                return cut.Name ?? featureName;
            }
            catch (Exception ex)
            {
                Log("FeatureCutThin2 فشل: " + ex.Message);
                return null;
            }
        }

        public bool FeatureExistsInConfiguration(string featureName, string configuration)
        {
            if (_doc == null || string.IsNullOrEmpty(featureName)) return false;

            try
            {
                if (!ActivateConfiguration(configuration)) return false;

                IFeature feature = _doc.FirstFeature() as IFeature;
                int guard = 0;
                while (feature != null && guard++ < 20000)
                {
                    if (string.Equals(feature.Name, featureName, StringComparison.OrdinalIgnoreCase))
                    {
                        bool suppressed = false;
                        try { suppressed = feature.IsSuppressed2(0, null); }
                        catch { try { suppressed = feature.IsSuppressed(); } catch { } }
                        return !suppressed;
                    }
                    feature = feature.GetNextFeature() as IFeature;
                }
                return false;
            }
            catch (Exception ex)
            {
                Log("FeatureExistsInConfiguration فشل: " + ex.Message);
                return false;
            }
        }
    }
}

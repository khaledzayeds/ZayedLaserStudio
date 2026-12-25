using System;
using System.Collections.Generic;
using ZayedLaser.Geometry;

namespace ZayedLaserStudio.Core.Hosting
{
    /// <summary>
    /// The few SolidWorks operations the flat/bent workflow needs. Keeping them behind an
    /// interface means the order of operations, the per-configuration loop and the failure
    /// handling can be tested without SolidWorks, and the interop surface stays in one small
    /// adapter (<see cref="SwHingeHost"/>).
    /// </summary>
    public interface IHingeHost
    {
        /// <summary>Creates the configuration if it is missing. Returns false if it is still absent.</summary>
        bool EnsureConfiguration(string name, string description);

        /// <summary>Activates a configuration. Returns false if SolidWorks refused.</summary>
        bool ActivateConfiguration(string name);

        /// <summary>Rebuilds the model and returns false if the rebuild failed.</summary>
        bool Rebuild();

        /// <summary>
        /// Draws the cut paths into a new sketch on the active configuration's plane.
        /// Points are in millimetres; the adapter converts to metres.
        /// </summary>
        bool CreateCutSketch(string sketchName, IList<CutPath> paths);

        /// <summary>
        /// Turns the sketch just created into a through-all thin cut of the given kerf width.
        /// Returns the created feature name, or null.
        /// </summary>
        string CreateThinCut(string featureName, double kerfMm);

        /// <summary>True when the named feature is present (not suppressed) in that configuration.</summary>
        bool FeatureExistsInConfiguration(string featureName, string configuration);

        /// <summary>Free-text progress line for the log and the result dialog.</summary>
        void Log(string message);
    }

    public sealed class ConfigurationOutcome
    {
        public string Configuration { get; set; }
        public string SketchName { get; set; }
        public string FeatureName { get; set; }
        public bool SketchCreated { get; set; }
        public bool CutCreated { get; set; }
        public bool VerifiedInConfiguration { get; set; }
        public string Error { get; set; }

        public bool Ok => SketchCreated && CutCreated && VerifiedInConfiguration && Error == null;
    }

    public sealed class FlatBentPlanResult
    {
        public List<ConfigurationOutcome> Configurations { get; } = new List<ConfigurationOutcome>();
        public List<string> Messages { get; } = new List<string>();
        public bool Success
        {
            get
            {
                if (Configurations.Count == 0) return false;
                foreach (ConfigurationOutcome outcome in Configurations)
                    if (!outcome.Ok) return false;
                return true;
            }
        }
    }

    /// <summary>
    /// The flat/bent workflow, in the one order that works: create both configurations first,
    /// then cut each of them while it is the active one. The Phase 1 tool cut only whichever
    /// configuration happened to be active, so the Bent configuration came out solid.
    /// </summary>
    public static class FlatBentPlanner
    {
        public const string FlatConfiguration = "Flat";
        public const string BentConfiguration = "Bent";

        public static FlatBentPlanResult Apply(
            IHingeHost host,
            string patternId,
            IList<CutPath> paths,
            double kerfMm,
            IList<string> configurations = null)
        {
            if (host == null) throw new ArgumentNullException(nameof(host));

            var result = new FlatBentPlanResult();
            IList<string> targets = configurations ?? new List<string> { FlatConfiguration, BentConfiguration };

            if (paths == null || paths.Count == 0)
            {
                result.Messages.Add("مفيش مسارات قص — مفيش حاجة تتنفذ.");
                return result;
            }

            foreach (string configuration in targets)
            {
                var outcome = new ConfigurationOutcome { Configuration = configuration };
                result.Configurations.Add(outcome);

                string safePattern = string.IsNullOrWhiteSpace(patternId) ? "pattern" : patternId;
                outcome.SketchName = "ZL_Hinge_" + safePattern + "_" + configuration;
                outcome.FeatureName = "ZL_Cut_" + safePattern + "_" + configuration;

                if (!host.EnsureConfiguration(configuration, DescriptionFor(configuration)))
                {
                    outcome.Error = "تعذّر إنشاء الـconfiguration " + configuration;
                    host.Log(outcome.Error);
                    continue;
                }

                if (!host.ActivateConfiguration(configuration))
                {
                    outcome.Error = "تعذّر تنشيط الـconfiguration " + configuration;
                    host.Log(outcome.Error);
                    continue;
                }

                outcome.SketchCreated = host.CreateCutSketch(outcome.SketchName, paths);
                if (!outcome.SketchCreated)
                {
                    outcome.Error = "تعذّر رسم اسكتش القص في " + configuration + " (مفيش مستوى/وش محدد؟)";
                    host.Log(outcome.Error);
                    continue;
                }

                string feature = host.CreateThinCut(outcome.FeatureName, kerfMm);
                outcome.CutCreated = !string.IsNullOrEmpty(feature);
                if (!outcome.CutCreated)
                {
                    outcome.Error = "تعذّر تنفيذ القص في " + configuration + " — اتأكد إن فيه جسم صلب تحت الاسكتش";
                    host.Log(outcome.Error);
                    continue;
                }

                host.Rebuild();

                // The point of the whole exercise: prove the cut really is in this configuration.
                outcome.VerifiedInConfiguration = host.FeatureExistsInConfiguration(outcome.FeatureName, configuration);
                if (!outcome.VerifiedInConfiguration)
                {
                    outcome.Error = "القص اتعمل بس مش موجود في " + configuration + " — راجع إعدادات الـconfiguration";
                    host.Log(outcome.Error);
                }
            }

            result.Messages.Add(result.Success
                ? "تم القص في " + string.Join(" و", targets) + "."
                : "فيه configuration لسه من غير قص — شوف الرسائل.");

            return result;
        }

        private static string DescriptionFor(string configuration)
        {
            if (string.Equals(configuration, FlatConfiguration, StringComparison.OrdinalIgnoreCase))
                return "النسخة المسطحة الجاهزة لتصدير DXF";
            if (string.Equals(configuration, BentConfiguration, StringComparison.OrdinalIgnoreCase))
                return "النسخة المثنية للـAssembly والرندر";
            return "Zayed Laser configuration";
        }
    }
}

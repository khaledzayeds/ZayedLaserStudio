using System;
using System.Collections.Generic;
using System.Globalization;
using SolidWorks.Interop.sldworks;

namespace ZayedLaserStudio.Core
{
    public static class EquationsHelper
    {
        /// <summary>
        /// Safely adds or updates a Global Variable (in mm) in the active Part/Assembly equation manager.
        /// </summary>
        public static void SetGlobalVariable(IModelDoc2 doc, string name, double valueMm)
        {
            if (doc == null) throw new ArgumentNullException(nameof(doc));
            IEquationMgr eqMgr = doc.GetEquationMgr();
            if (eqMgr == null)
                throw new InvalidOperationException("تعذّر الوصول إلى مدير المعادلات (Equations Manager) في الملف.");

            string formattedValue = valueMm.ToString("0.####", CultureInfo.InvariantCulture) + "mm";
            string equation = $"\"{name}\" = {formattedValue}";

            int existingIndex = FindEquationIndex(eqMgr, name);
            if (existingIndex >= 0)
            {
                eqMgr.set_Equation(existingIndex, equation);
            }
            else
            {
                eqMgr.Add2(-1, equation, true);
            }
        }

        public static double? GetGlobalVariable(IModelDoc2 doc, string name)
        {
            if (doc == null) return null;
            IEquationMgr eqMgr = doc.GetEquationMgr();
            if (eqMgr == null) return null;

            int idx = FindEquationIndex(eqMgr, name);
            if (idx < 0) return null;

            // Evaluate equation value (returns mm or model units; use get_Value which is in meters for length vars or parse string)
            string eq = eqMgr.get_Equation(idx);
            if (string.IsNullOrWhiteSpace(eq)) return null;

            int eqSign = eq.IndexOf('=');
            if (eqSign < 0) return null;
            string rhs = eq.Substring(eqSign + 1).Trim().Replace("mm", "").Trim();
            if (double.TryParse(rhs, NumberStyles.Float, CultureInfo.InvariantCulture, out double val))
                return val;

            return null;
        }

        public static int FindEquationIndex(IEquationMgr eqMgr, string name)
        {
            int count = eqMgr.GetCount();
            string prefix = $"\"{name}\"";
            for (int i = 0; i < count; i++)
            {
                string eq = eqMgr.get_Equation(i);
                if (eq != null && eq.TrimStart().StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                    return i;
            }
            return -1;
        }

        public static List<string> EnsureConfiguration(IModelDoc2 doc, string configName, string description)
        {
            var created = new List<string>();
            IConfigurationManager cfgMgr = doc.ConfigurationManager;
            if (cfgMgr == null) return created;

            object[] namesObj = doc.GetConfigurationNames() as object[];
            bool exists = false;
            if (namesObj != null)
            {
                foreach (var n in namesObj)
                {
                    if (string.Equals(n?.ToString(), configName, StringComparison.OrdinalIgnoreCase))
                    {
                        exists = true;
                        break;
                    }
                }
            }

            if (!exists)
            {
                cfgMgr.AddConfiguration2(
                    configName,
                    description,
                    "",
                    0,
                    "",
                    "",
                    true);
                created.Add(configName);
            }
            return created;
        }
    }
}

using System;
using System.Collections.Generic;
using System.Text;
using SolidWorks.Interop.sldworks;
using SolidWorks.Interop.swconst;
using ZayedLaserStudio.Core;

namespace ZayedLaserStudio.Features
{
    public static class InitPartTool
    {
        public static void Run(ISldWorks swApp, StudioSettings settings)
        {
            if (swApp == null) return;
            IModelDoc2 doc = swApp.ActiveDoc as IModelDoc2;
            if (doc == null)
            {
                System.Windows.MessageBox.Show(
                    "من فضلك افتح ملف Part أولًا قبل تهيئة ملف الليزر.",
                    Addin.AddinTitle,
                    System.Windows.MessageBoxButton.OK,
                    System.Windows.MessageBoxImage.Warning);
                return;
            }

            if (doc.GetType() != (int)swDocumentTypes_e.swDocPART)
            {
                System.Windows.MessageBox.Show(
                    "هذه الأداة تعمل على ملفات الـ Part فقط.",
                    Addin.AddinTitle,
                    System.Windows.MessageBoxButton.OK,
                    System.Windows.MessageBoxImage.Warning);
                return;
            }

            try
            {
                // 1) Set core laser Global Variables
                EquationsHelper.SetGlobalVariable(doc, "T", settings.DefaultThicknessMm);
                EquationsHelper.SetGlobalVariable(doc, "Kerf", settings.DefaultKerfMm);
                EquationsHelper.SetGlobalVariable(doc, "Fit_Clearance", settings.DefaultFitClearanceMm);
                EquationsHelper.SetGlobalVariable(doc, "Min_Bridge", settings.DefaultMinBridgeMm);
                EquationsHelper.SetGlobalVariable(doc, "R_Min", settings.DefaultMinBendRadiusMm);

                // 2) Ensure Flat & Bent configurations exist
                var createdConfigs = new List<string>();
                createdConfigs.AddRange(EquationsHelper.EnsureConfiguration(doc, "Flat", "النسخة المسطحة الجاهزة لتصدير DXF"));
                createdConfigs.AddRange(EquationsHelper.EnsureConfiguration(doc, "Bent", "النسخة المثنية للـ Assembly والرندر"));

                // 3) Activate Flat as default working config and rebuild
                doc.ShowConfiguration2("Flat");
                doc.EditRebuild3();

                var sb = new StringBuilder();
                sb.AppendLine("تمت تهيئة ملف الليزر بنجاح!");
                sb.AppendLine();
                sb.AppendLine("المتغيرات العامة (Equations):");
                sb.AppendLine($"• T = {settings.DefaultThicknessMm:0.##} mm");
                sb.AppendLine($"• Kerf = {settings.DefaultKerfMm:0.###} mm");
                sb.AppendLine($"• Fit_Clearance = {settings.DefaultFitClearanceMm:0.##} mm");
                sb.AppendLine($"• Min_Bridge = {settings.DefaultMinBridgeMm:0.##} mm");
                sb.AppendLine($"• R_Min = {settings.DefaultMinBendRadiusMm:0.##} mm");
                sb.AppendLine();
                sb.AppendLine("الـ Configurations الجاهزة: Flat (النشطة) / Bent");
                if (createdConfigs.Count > 0)
                    sb.AppendLine($"(تم إنشاء: {string.Join(", ", createdConfigs)})");

                System.Windows.MessageBox.Show(
                    sb.ToString(),
                    Addin.AddinTitle,
                    System.Windows.MessageBoxButton.OK,
                    System.Windows.MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                System.Windows.MessageBox.Show(
                    "حدث خطأ أثناء تهيئة الملف:\n" + ex.Message,
                    Addin.AddinTitle,
                    System.Windows.MessageBoxButton.OK,
                    System.Windows.MessageBoxImage.Error);
            }
        }
    }
}

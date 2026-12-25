using System;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms.Integration;
using Microsoft.Win32;
using SolidWorks.Interop.sldworks;
using SolidWorks.Interop.swconst;
using SolidWorks.Interop.swpublished;
using ZayedLaserStudio.Core;
using ZayedLaserStudio.UI;

namespace ZayedLaserStudio
{
    [ComVisible(true)]
    [Guid("9D6A4E12-7B5F-4A28-8C3E-1F5B2D9E4A01")]
    [ProgId("ZayedLaserStudio.Addin")]
    public class Addin : ISwAddin
    {
        public const string AddinGuid = "{9D6A4E12-7B5F-4A28-8C3E-1F5B2D9E4A01}";
        public const string AddinTitle = "Zayed Laser Studio";
        public const string AddinDescription = "Laser-cut living-hinge, DXF export, and Zayed Designs bundle tools for SolidWorks 2024.";

        private const int MainCmdGroupId = 1001;
        private const int CmdInitPart = 1;
        private const int CmdLivingHinge = 2;
        private const int CmdLibrary = 3;
        private const int CmdThickness = 4;
        private const int CmdExportDxf = 5;
        private const int CmdShowcase = 6;
        private const int CmdBuildBundle = 7;
        private const int CmdSettings = 8;

        private ISldWorks _swApp;
        private ICommandManager _cmdMgr;
        private ITaskpaneView _taskpaneView;
        private ElementHost _wpfHost;
        private StudioTaskPane _taskPaneControl;
        private int _addinCookie;
        private StudioSettings _settings;

        private string AddinDir => Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location) ?? "";

        #region ISwAddin Implementation

        public bool ConnectToSW(object ThisSW, int Cookie)
        {
            _swApp = (ISldWorks)ThisSW;
            _addinCookie = Cookie;
            _settings = SettingsService.Load();

            _swApp.SetAddinCallbackInfo2(0, this, _addinCookie);
            _cmdMgr = _swApp.GetCommandManager(_addinCookie);

            BuildCommandManager();
            BuildTaskPane();
            AttachEvents();

            UpdateTaskPaneStatus();
            return true;
        }

        public bool DisconnectFromSW()
        {
            try
            {
                DetachEvents();

                if (_taskpaneView != null)
                {
                    _taskpaneView.DeleteView();
                    Marshal.ReleaseComObject(_taskpaneView);
                    _taskpaneView = null;
                }

                if (_wpfHost != null)
                {
                    _wpfHost.Dispose();
                    _wpfHost = null;
                }

                if (_cmdMgr != null)
                {
                    _cmdMgr.RemoveCommandGroup(MainCmdGroupId);
                    Marshal.ReleaseComObject(_cmdMgr);
                    _cmdMgr = null;
                }

                if (_swApp != null)
                {
                    Marshal.ReleaseComObject(_swApp);
                    _swApp = null;
                }

                GC.Collect();
                GC.WaitForPendingFinalizers();
                return true;
            }
            catch
            {
                return false;
            }
        }

        #endregion

        #region CommandManager Ribbon Tab ("Zayed Laser")

        private void BuildCommandManager()
        {
            int errors = 0;
            bool ignorePrevious = false;
            object registryIDs = null;

            bool getDataResult = _cmdMgr.GetGroupDataFromRegistry(MainCmdGroupId, out registryIDs);
            int[] knownIDs = new[]
            {
                CmdInitPart, CmdLivingHinge, CmdLibrary, CmdThickness,
                CmdExportDxf, CmdShowcase, CmdBuildBundle, CmdSettings
            };

            if (getDataResult && registryIDs != null)
            {
                ignorePrevious = !CompareIDs((int[])registryIDs, knownIDs);
            }

            ICommandGroup cmdGroup = _cmdMgr.CreateCommandGroup2(
                MainCmdGroupId,
                "Zayed Laser",
                "Zayed Laser Studio Tools",
                "Laser-cut workflow tools for SolidWorks 2024",
                -1,
                ignorePrevious,
                ref errors);

            string iconDir = Path.Combine(AddinDir, "Icons");
            string[] iconSizes =
            {
                Path.Combine(iconDir, "toolbar_20.png"),
                Path.Combine(iconDir, "toolbar_32.png"),
                Path.Combine(iconDir, "toolbar_40.png"),
                Path.Combine(iconDir, "toolbar_64.png"),
                Path.Combine(iconDir, "toolbar_96.png"),
                Path.Combine(iconDir, "toolbar_128.png")
            };
            cmdGroup.IconList = iconSizes;
            cmdGroup.MainIconList = iconSizes;

            int menuOpt = (int)(swCommandItemType_e.swMenuItem | swCommandItemType_e.swToolbarItem);

            int idxInit = cmdGroup.AddCommandItem2("Init Part", -1, "Initialize laser global variables & Flat/Bent configs", "Init Laser Part", 0, nameof(OnInitPart), nameof(EnableAlways), CmdInitPart, menuOpt);
            int idxHinge = cmdGroup.AddCommandItem2("Living Hinge", -1, "Convert open sketch lines to Thin Cut + Flat/Bent", "Living Hinge Tool", 1, nameof(OnLivingHinge), nameof(EnableAlways), CmdLivingHinge, menuOpt);
            int idxLib = cmdGroup.AddCommandItem2("Library", -1, "Insert hinge, joinery, or 100x100mm Fit-Test blocks", "Design Library", 2, nameof(OnLibrary), nameof(EnableAlways), CmdLibrary, menuOpt);
            int idxThick = cmdGroup.AddCommandItem2("Thickness", -1, "Generate 3mm / 4mm / 6mm variants & check interference", "Thickness Variants", 3, nameof(OnThicknessVariants), nameof(EnableAlways), CmdThickness, menuOpt);
            int idxDxf = cmdGroup.AddCommandItem2("Export DXF", -1, "Export Flat parts with CUT/SCORE/ENGRAVE/GUIDE layers", "Export Laser DXF", 4, nameof(OnExportDxf), nameof(EnableAlways), CmdExportDxf, menuOpt);
            int idxShow = cmdGroup.AddCommandItem2("Showcase", -1, "Export renders, Exploded View & .glb 3D preview", "Export Showcase", 5, nameof(OnShowcase), nameof(EnableAlways), CmdShowcase, menuOpt);
            int idxBundle = cmdGroup.AddCommandItem2("Site Bundle", -1, "Package ZD-XXX-name.zip ready for zayed-design.web.app", "Build Site Bundle", 6, nameof(OnBuildBundle), nameof(EnableAlways), CmdBuildBundle, menuOpt);
            int idxSet = cmdGroup.AddCommandItem2("Settings", -1, "Configure thickness profiles, kerf & workspace paths", "Settings", 7, nameof(OnSettings), nameof(EnableAlways), CmdSettings, menuOpt);

            cmdGroup.HasToolbar = true;
            cmdGroup.HasMenu = true;
            cmdGroup.Activate();

            int[] docTypes =
            {
                (int)swDocumentTypes_e.swDocPART,
                (int)swDocumentTypes_e.swDocASSEMBLY,
                (int)swDocumentTypes_e.swDocDRAWING
            };

            int textType = (int)swCommandTabButtonTextDisplay_e.swCommandTabButton_TextBelow;
            int[] allCmdIds =
            {
                cmdGroup.get_CommandID(idxInit),
                cmdGroup.get_CommandID(idxHinge),
                cmdGroup.get_CommandID(idxLib),
                cmdGroup.get_CommandID(idxThick),
                cmdGroup.get_CommandID(idxDxf),
                cmdGroup.get_CommandID(idxShow),
                cmdGroup.get_CommandID(idxBundle),
                cmdGroup.get_CommandID(idxSet)
            };
            int[] allTextTypes =
            {
                textType, textType, textType, textType,
                textType, textType, textType, textType
            };

            foreach (int docType in docTypes)
            {
                CommandTab cmdTab = _cmdMgr.GetCommandTab(docType, "Zayed Laser");
                if (cmdTab != null && ignorePrevious)
                {
                    _cmdMgr.RemoveCommandTab(cmdTab);
                    cmdTab = null;
                }
                if (cmdTab == null)
                {
                    cmdTab = _cmdMgr.AddCommandTab(docType, "Zayed Laser");
                    CommandTabBox tabBox = cmdTab.AddCommandTabBox();
                    tabBox.AddCommands(allCmdIds, allTextTypes);
                }
            }
        }

        private static bool CompareIDs(int[] storedIDs, int[] addinIDs)
        {
            if (storedIDs == null || addinIDs == null || storedIDs.Length != addinIDs.Length)
                return false;

            for (int i = 0; i < storedIDs.Length; i++)
            {
                if (storedIDs[i] != addinIDs[i])
                    return false;
            }
            return true;
        }

        #endregion

        #region Task Pane (WPF hosted inside WinForms ElementHost)

        private void BuildTaskPane()
        {
            string tpIcon = Path.Combine(AddinDir, "Icons", "taskpane_20.png");
            _taskpaneView = _swApp.CreateTaskpaneView2(tpIcon, "Zayed Laser Studio");

            _taskPaneControl = new StudioTaskPane(
                onInitPart: OnInitPart,
                onLivingHinge: OnLivingHinge,
                onLibrary: OnLibrary,
                onThickness: OnThicknessVariants,
                onExportDxf: OnExportDxf,
                onShowcase: OnShowcase,
                onBuildBundle: OnBuildBundle,
                onSettings: OnSettings);

            _wpfHost = new ElementHost
            {
                Dock = System.Windows.Forms.DockStyle.Fill,
                Child = _taskPaneControl
            };
            _wpfHost.CreateControl();
            _taskpaneView.DisplayWindowFromHandlex64(_wpfHost.Handle.ToInt64());
        }

        private void UpdateTaskPaneStatus()
        {
            if (_taskPaneControl == null || _swApp == null) return;
            IModelDoc2 doc = _swApp.ActiveDoc as IModelDoc2;
            string title = doc == null ? "لا يوجد ملف مفتوح" : Path.GetFileName(doc.GetTitle());
            string kind = doc == null
                ? "—"
                : ((swDocumentTypes_e)doc.GetType()).ToString().Replace("swDoc", "");

            _taskPaneControl.Dispatcher.Invoke(() =>
            {
                _taskPaneControl.UpdateStatus(title, kind, _settings);
            });
        }

        #endregion

        #region SolidWorks Events

        private void AttachEvents()
        {
            if (_swApp is SldWorks sw)
            {
                sw.ActiveDocChangeNotify += OnActiveDocChange;
                sw.FileNewNotify2 += OnFileNewNotify;
            }
        }

        private void DetachEvents()
        {
            if (_swApp is SldWorks sw)
            {
                sw.ActiveDocChangeNotify -= OnActiveDocChange;
                sw.FileNewNotify2 -= OnFileNewNotify;
            }
        }

        private int OnActiveDocChange()
        {
            UpdateTaskPaneStatus();
            return 0;
        }

        private int OnFileNewNotify(object NewDoc, int DocType, string TemplateName)
        {
            UpdateTaskPaneStatus();
            return 0;
        }

        #endregion

        #region Command Callbacks

        public int EnableAlways() => 1;

        public void OnInitPart() => ShowPhaseMessage("تهيئة ملف ليزر (Init Laser Part)", "المرحلة 2",
            "هيضيف تلقائيًا متغيرات T / Kerf / Fit_Clearance / Min_Bridge ويجهّز نسختي Flat و Bent.");

        public void OnLivingHinge() => ShowPhaseMessage("أداة Living Hinge", "المرحلة 2",
            "هتحوّل الخطوط المفتوحة لـ Thin Cut بعرض Kerf وتجهز Flat ↔ Bent مع فحص R_min.");

        public void OnLibrary() => ShowPhaseMessage("مكتبة الأنماط والتعاشيق", "المرحلة 4",
            "هتدرج أنماط Living Hinge ووصلات Tab/Slot ومربع معايرة 100×100 مم ومشط Fit-Test.");

        public void OnThicknessVariants() => ShowPhaseMessage("توليد السمكات المتعددة", "المرحلة 3",
            "هتطلع نسخ 3mm / 4mm / 6mm وتشغّل فحص التداخل Interference Detection.");

        public void OnExportDxf() => ShowPhaseMessage("تصدير DXF للقص", "المرحلة 3",
            "هتصدّر الأجزاء المسطحة بطبقات CUT / SCORE / ENGRAVE / GUIDE جاهزة لـ CorelDRAW.");

        public void OnShowcase() => ShowPhaseMessage("تصدير العرض 3D و .glb", "المرحلة 5",
            "هتصدّر صور العرض وExploded View وموديل .glb تفاعلي للموقع.");

        public void OnBuildBundle() => ShowPhaseMessage("تجهيز حزمة الموقع ZIP", "المرحلة 5",
            "هتشغّل bundle_packager.py وتطلع ملف ZD-XXX-name.zip جاهز للرفع على zayed-design.web.app.");

        public void OnSettings()
        {
            var dlg = new SettingsDialog(_settings);
            if (dlg.ShowDialog() == true)
            {
                _settings = dlg.UpdatedSettings;
                SettingsService.Save(_settings);
                UpdateTaskPaneStatus();
            }
        }

        private void ShowPhaseMessage(string toolName, string phase, string details)
        {
            System.Windows.MessageBox.Show(
                $"الأداة: {toolName}\n" +
                $"الحالة: جاهزة في التبويب — وسيتم تفعيل منطقها في ({phase}).\n\n" +
                details,
                AddinTitle,
                System.Windows.MessageBoxButton.OK,
                System.Windows.MessageBoxImage.Information);
        }

        #endregion

        #region COM Registration

        [ComRegisterFunction]
        public static void RegisterFunction(Type t)
        {
            try
            {
                string keyPath = $@"SOFTWARE\SolidWorks\Addins\{AddinGuid}";
                using (RegistryKey key = Registry.LocalMachine.CreateSubKey(keyPath))
                {
                    key?.SetValue(null, 0);
                    key?.SetValue("Description", AddinDescription);
                    key?.SetValue("Title", AddinTitle);
                }

                string startupPath = $@"Software\SolidWorks\AddInsStartup\{AddinGuid}";
                using (RegistryKey startupKey = Registry.CurrentUser.CreateSubKey(startupPath))
                {
                    startupKey?.SetValue(null, 1, RegistryValueKind.DWord);
                }
            }
            catch (Exception ex)
            {
                System.Windows.MessageBox.Show("COM Register error: " + ex.Message, AddinTitle);
            }
        }

        [ComUnregisterFunction]
        public static void UnregisterFunction(Type t)
        {
            try
            {
                Registry.LocalMachine.DeleteSubKey($@"SOFTWARE\SolidWorks\Addins\{AddinGuid}", false);
                Registry.CurrentUser.DeleteSubKey($@"Software\SolidWorks\AddInsStartup\{AddinGuid}", false);
            }
            catch
            {
                // Ignore cleanup errors
            }
        }

        #endregion
    }
}

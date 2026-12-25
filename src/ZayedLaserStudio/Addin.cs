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
using ZayedLaserStudio.Features;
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
            // Nothing may escape ConnectToSW: an unhandled exception here makes SolidWorks
            // drop the add-in with no message and no trace of what failed.
            try
            {
                _swApp = ThisSW as ISldWorks;
                if (_swApp == null) return false;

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
            catch (Exception ex)
            {
                // Report once, then leave the host running: a half-built add-in is better
                // than a broken SolidWorks session.
                ShowStartupError(ex);
                TryCleanupAfterFailedConnect();
                return false;
            }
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

                _taskPaneControl = null;

                if (_cmdMgr != null)
                {
                    // RemoveCommandGroup2 also clears the registry entry; the old
                    // RemoveCommandGroup left a stale group behind on every reload.
                    _cmdMgr.RemoveCommandGroup2(MainCmdGroupId, true);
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

        private void TryCleanupAfterFailedConnect()
        {
            try
            {
                DetachEvents();
            }
            catch { }

            try
            {
                if (_taskpaneView != null)
                {
                    _taskpaneView.DeleteView();
                    Marshal.ReleaseComObject(_taskpaneView);
                    _taskpaneView = null;
                }
            }
            catch { }

            try
            {
                if (_wpfHost != null)
                {
                    _wpfHost.Dispose();
                    _wpfHost = null;
                }
            }
            catch { }

            try
            {
                if (_cmdMgr != null)
                {
                    _cmdMgr.RemoveCommandGroup2(MainCmdGroupId, true);
                    Marshal.ReleaseComObject(_cmdMgr);
                    _cmdMgr = null;
                }
            }
            catch { }
        }

        private void ShowStartupError(Exception ex)
        {
            try
            {
                System.Windows.MessageBox.Show(
                    "تعذّر تحميل إضافة Zayed Laser Studio:\n" + ex.Message +
                    "\n\nالتفاصيل الكاملة في: " + LogPath,
                    AddinTitle,
                    System.Windows.MessageBoxButton.OK,
                    System.Windows.MessageBoxImage.Error);
            }
            catch
            {
                // A message box can fail too (no interactive desktop); the log file remains.
            }
        }

        private static string LogPath => Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "ZayedLaserStudio",
            "addin.log");

        internal static void Log(string message)
        {
            try
            {
                string dir = Path.GetDirectoryName(LogPath);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                    Directory.CreateDirectory(dir);

                File.AppendAllText(
                    LogPath,
                    DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "  " + message + Environment.NewLine,
                    new System.Text.UTF8Encoding(false));
            }
            catch
            {
                // Logging must never throw into SolidWorks.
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

            if (_taskpaneView == null)
            {
                // The ribbon still works without the task pane, so log and carry on rather
                // than failing the whole add-in load.
                Log("CreateTaskpaneView2 returned null; task pane skipped.");
                return;
            }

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
            try
            {
                if (_taskPaneControl == null || _swApp == null) return;

                IModelDoc2 doc = _swApp.ActiveDoc as IModelDoc2;

                string title;
                string kind;
                if (doc == null)
                {
                    title = "لا يوجد ملف مفتوح";
                    kind = "—";
                }
                else
                {
                    string rawTitle = null;
                    try { rawTitle = doc.GetTitle(); } catch { }
                    title = string.IsNullOrEmpty(rawTitle) ? "(بدون اسم)" : Path.GetFileName(rawTitle);
                    kind = ((swDocumentTypes_e)doc.GetType()).ToString().Replace("swDoc", "");
                }

                // BeginInvoke, not Invoke: this runs from a SolidWorks notification thread and
                // Invoke would block that thread until the UI thread is free. During document
                // load and shutdown that is how add-ins deadlock SolidWorks.
                StudioTaskPane pane = _taskPaneControl;
                StudioSettings settings = _settings;
                pane.Dispatcher.BeginInvoke(new Action(() =>
                {
                    try
                    {
                        pane.UpdateStatus(title, kind, settings);
                    }
                    catch (Exception ex)
                    {
                        Log("Task pane update failed: " + ex.Message);
                    }
                }));
            }
            catch (Exception ex)
            {
                Log("UpdateTaskPaneStatus failed: " + ex.Message);
            }
        }

        #endregion

        #region SolidWorks Events

        private void AttachEvents()
        {
            try
            {
                if (_swApp is SldWorks sw)
                {
                    sw.ActiveDocChangeNotify += OnActiveDocChange;
                    sw.FileNewNotify2 += OnFileNewNotify;
                }
            }
            catch (Exception ex)
            {
                Log("AttachEvents failed: " + ex.Message);
            }
        }

        private void DetachEvents()
        {
            try
            {
                if (_swApp is SldWorks sw)
                {
                    sw.ActiveDocChangeNotify -= OnActiveDocChange;
                    sw.FileNewNotify2 -= OnFileNewNotify;
                }
            }
            catch (Exception ex)
            {
                Log("DetachEvents failed: " + ex.Message);
            }
        }

        // These two run on SolidWorks' notification thread, mid-document-load. Anything that
        // throws here is swallowed by COM and shows up later as a "SolidWorks has stopped
        // working" dialog, so both are wrapped and always return 0.
        private int OnActiveDocChange()
        {
            try
            {
                UpdateTaskPaneStatus();
            }
            catch (Exception ex)
            {
                Log("OnActiveDocChange failed: " + ex.Message);
            }
            return 0;
        }

        private int OnFileNewNotify(object NewDoc, int DocType, string TemplateName)
        {
            try
            {
                UpdateTaskPaneStatus();
            }
            catch (Exception ex)
            {
                Log("OnFileNewNotify failed: " + ex.Message);
            }
            return 0;
        }

        #endregion

        #region Command Callbacks

        public int EnableAlways() => 1;

        public void OnInitPart() => SafeRun("Init Part", () => InitPartTool.Run(_swApp, _settings));

        public void OnLivingHinge() => SafeRun("Living Hinge", () => LivingHingeTool.Run(_swApp, _settings));

        /// <summary>
        /// Runs a ribbon/task-pane command so that no exception can cross the COM boundary.
        /// </summary>
        private static void SafeRun(string toolName, Action action)
        {
            try
            {
                action();
            }
            catch (Exception ex)
            {
                Log(toolName + " failed: " + ex);
                try
                {
                    System.Windows.MessageBox.Show(
                        "حدث خطأ في أداة " + toolName + ":\n" + ex.Message,
                        AddinTitle,
                        System.Windows.MessageBoxButton.OK,
                        System.Windows.MessageBoxImage.Error);
                }
                catch { }
            }
        }

        public void OnLibrary() => SafeRun("Library", () => ShowPhaseMessage("مكتبة الأنماط والتعاشيق", "المرحلة 4",
            "هتدرج أنماط Living Hinge ووصلات Tab/Slot ومربع معايرة 100×100 مم ومشط Fit-Test."));

        public void OnThicknessVariants() => SafeRun("Thickness Variants", () => ShowPhaseMessage("توليد السمكات المتعددة", "المرحلة 3",
            "هتطلع نسخ 3mm / 4mm / 6mm وتشغّل فحص التداخل Interference Detection."));

        public void OnExportDxf() => SafeRun("Export DXF", () => ExportDxfTool.Run(_swApp, _settings));

        public void OnShowcase() => SafeRun("Showcase", () => ShowPhaseMessage("تصدير العرض 3D و .glb", "المرحلة 5",
            "هتصدّر صور العرض وExploded View وموديل .glb تفاعلي للموقع."));

        public void OnBuildBundle() => SafeRun("Site Bundle", () => ShowPhaseMessage("تجهيز حزمة الموقع ZIP", "المرحلة 5",
            "هتشغّل bundle_packager.py وتطلع ملف ZD-XXX-name.zip جاهز للرفع على zayed-design.web.app."));

        public void OnSettings() => SafeRun("Settings", () =>
        {
            var dlg = new SettingsDialog(_settings);
            if (dlg.ShowDialog() == true)
            {
                _settings = dlg.UpdatedSettings ?? _settings;
                SettingsService.Save(_settings);
                UpdateTaskPaneStatus();
            }
        });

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

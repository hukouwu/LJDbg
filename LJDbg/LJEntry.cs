using Community.VisualStudio.Toolkit;
using EnvDTE;
using EnvDTE80;
using Microsoft.VisualStudio.Shell;
using Microsoft.VisualStudio.Shell.Interop;
using System;
using System.Collections.Generic;
using System.ComponentModel.Design;
using System.Diagnostics;
using System.IO;
using System.Text;
using Task = System.Threading.Tasks.Task;

namespace LJDbg
{
    internal sealed class LJEntry
    {
        public const int LjMemCommandId = 0x0100;
        public const int LjRegCommandId = 0x0101;
        public static readonly Guid guidLJDbgPackageCmdSet = new Guid("337ce270-2416-4c64-a26f-2c38ae5cb0d9");
        private readonly AsyncPackage package;
        public static DTE2 _dte;
        private static EnvDTE.DebuggerEvents _debuggerEvents;
        private ToolWindowPane _memoryWindow;
        private static int _windowInstanceCount = 0;

        public event EventHandler LJMemUpdated;
        public event EventHandler LJRegUpdated;

        private static string confFile = "lj_view.cnf";

        private LJEntry(AsyncPackage package, OleMenuCommandService commandService)
        {
            this.package = package ?? throw new ArgumentNullException(nameof(package));
            commandService = commandService ?? throw new ArgumentNullException(nameof(commandService));

            var ljMemMenuCommandID = new CommandID(guidLJDbgPackageCmdSet, LjMemCommandId);
            var ljMemMenuItem = new MenuCommand(this.ExecuteMem, ljMemMenuCommandID);

            var ljRegMenuCommandID = new CommandID(guidLJDbgPackageCmdSet, LjRegCommandId);
            var ljRegMenuItem = new MenuCommand(this.ExecuteReg, ljRegMenuCommandID);

            commandService.AddCommand(ljMemMenuItem);
            commandService.AddCommand(ljRegMenuItem);
        }

        public static LJEntry Instance
        {
            get;
            private set;
        }
        public static DTE2 DTEInstance
        {
            get
            {
                return _dte;
            }
        }

        public static string getConfParam(string pnm)
        {
            string configFile = Path.GetDirectoryName(_dte.Solution.FullName);
            string file = Path.Combine(configFile, confFile);
            try
            {
                if (File.Exists(file))
                {
                    string pnmPx = pnm + "：";
                    string str = File.ReadAllText(file);
                    StringReader sr = new StringReader(str);
                    for (string sl = sr.ReadLine(); sl != null; sl = sr.ReadLine())
                    {
                        sl = sl.Trim();
                        if (sl.StartsWith(pnmPx))
                        {
                            return sl.Substring(pnmPx.Length);
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Load failed: {ex.Message}");
            }

            return "";
        }
        public static bool setConfParam(string pnm, string pval)
        {
            if (pnm == null || pnm.Trim() == "") return false;
            pnm = pnm.Trim();

            string configFile = Path.GetDirectoryName(_dte.Solution.FullName);
            string file = Path.Combine(configFile, confFile);

            StringBuilder sb = new StringBuilder();
            try
            {
                if (File.Exists(file))
                {
                    string pnmPx = pnm + "：";
                    string str = File.ReadAllText(file);
                    StringReader sr = new StringReader(str);
                    for (string sl = sr.ReadLine(); sl != null; sl = sr.ReadLine())
                    {
                        sl = sl.Trim();
                        if (sl.StartsWith(pnmPx))
                        {
                            sb.Append(pnmPx + pval + "\n");
                            pnm = "";
                        }
                        else
                        {
                            if (sl.Contains("：")) sb.Append(sl + "\n");
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Load failed: {ex.Message}");
            }

            if (pnm != "")
            {
                string pnmPx = pnm + "：";
                sb.Append(pnmPx + pval);
            }

            Directory.CreateDirectory(Path.GetDirectoryName(file));
            File.WriteAllText(file, sb.ToString());
            return true;
        }

        private Microsoft.VisualStudio.Shell.IAsyncServiceProvider ServiceProvider
        {
            get
            {
                return this.package;
            }
        }

        public static async Task InitializeAsync(AsyncPackage package)
        {
            Debug.WriteLine(">>> LJEntry InitializeAsync");
            await ThreadHelper.JoinableTaskFactory.SwitchToMainThreadAsync(package.DisposalToken);

            OleMenuCommandService commandService = await package.GetServiceAsync(typeof(IMenuCommandService)) as OleMenuCommandService;
            Instance = new LJEntry(package, commandService);

            _dte = await VS.GetServiceAsync<DTE, DTE2>();
            if (_dte != null)
            {
                Debug.WriteLine(">>> DTE acquired successfully.");
                _debuggerEvents = _dte.Events.DebuggerEvents;
                _debuggerEvents.OnEnterBreakMode += DebuggerEvents_OnEnterBreakMode;
                Debug.WriteLine(">>> [LJEntry] Debugger event subscribed.");
            }
            else
            {
                Debug.WriteLine(">>> Failed to acquire DTE.");
            }
        }
        

        private static void DebuggerEvents_OnEnterBreakMode(dbgEventReason Reason, ref dbgExecutionAction ExecutionAction)
        {
            uint currentProcessId = 0;
            Debug.WriteLine(">>> Break Mode Entered!");
            if (_dte?.Debugger?.CurrentProcess != null)
            {
                currentProcessId = (uint)_dte.Debugger.CurrentProcess.ProcessID;
            }
            else
            {
                return;
            }

            Instance?.LJMemUpdated?.Invoke(Instance, EventArgs.Empty);
            Instance?.LJRegUpdated?.Invoke(Instance, EventArgs.Empty);
        }

        private void ExecuteMem(object sender, EventArgs e)
        {
            Debug.WriteLine(">>> LJEntry ExecuteMem!");
            ThreadHelper.ThrowIfNotOnUIThread();
            int instanceId = 0;

            // 显示工具窗口
            var window = package.FindToolWindow(typeof(MemoryWindowPane), instanceId, true);
            if ((null == window) || (null == window.Frame))
            {
                throw new NotSupportedException("Cannot create tool window");
            }

            IVsWindowFrame windowFrame = (IVsWindowFrame)window.Frame;
            Microsoft.VisualStudio.ErrorHandler.ThrowOnFailure(windowFrame.Show());
        }
        private void ExecuteReg(object sender, EventArgs e)
        {
            Debug.WriteLine(">>> LJEntry ExecuteReg!");
            ThreadHelper.ThrowIfNotOnUIThread();
            int instanceId = 0;

            // 显示工具窗口
            var window = package.FindToolWindow(typeof(RegisterWindowPane), instanceId, true);
            if ((null == window) || (null == window.Frame))
            {
                throw new NotSupportedException("Cannot create tool window");
            }

            IVsWindowFrame windowFrame = (IVsWindowFrame)window.Frame;
            Microsoft.VisualStudio.ErrorHandler.ThrowOnFailure(windowFrame.Show());
        }

    }
}

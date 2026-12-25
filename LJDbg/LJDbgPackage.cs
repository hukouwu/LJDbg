using Microsoft.VisualStudio.Shell;
using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;

namespace LJDbg
{
    [PackageRegistration(UseManagedResourcesOnly = true, AllowsBackgroundLoading = true)]
    [Guid(LJDbgPackage.PackageGuidString)]
    [ProvideMenuResource("Menus.ctmenu", 1)]
    [ProvideToolWindow(typeof(MemoryWindowPane))]
    [ProvideToolWindow(typeof(RegisterWindowPane))]
    public sealed class LJDbgPackage : AsyncPackage
    {
        public static LJDbgPackage Instance
        {
            get;
            private set;
        }

        public const string PackageGuidString = "74adb01c-5955-4378-ac7d-14d17cee2bc6";


        #region Package Members

        protected override async Task InitializeAsync(CancellationToken cancellationToken, IProgress<ServiceProgressData> progress)
        {
            Instance = this;
            Debug.WriteLine(">>> Package InitializeAsync!");
            await this.JoinableTaskFactory.SwitchToMainThreadAsync(cancellationToken);
            await LJEntry.InitializeAsync(this);
        }


        #endregion
    }
}

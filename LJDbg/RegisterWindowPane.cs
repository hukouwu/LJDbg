using Microsoft.VisualStudio.Shell;
using System;
using System.Runtime.InteropServices;

namespace LJDbg
{
    [Guid("a9b07f24-e452-402c-9c15-ff700c6929f8")]
    public class RegisterWindowPane : ToolWindowPane
    {
        public RegisterWindowPane() : base(null)
        {
            this.Caption = "LJRegister";
            this.Content = new RegisterViewerControl();
        }

    }
}

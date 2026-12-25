using Microsoft.VisualStudio.Shell;
using System;
using System.Runtime.InteropServices;

namespace LJDbg
{
    [Guid("18e7f4bb-dc25-4478-b61c-5d264bf9d80c")]
    public class MemoryWindowPane : ToolWindowPane
    {
        public MemoryWindowPane() : base(null)
        {
            this.Caption = "LJMemory";
            this.Content = new MemoryViewerControl();
        }
    }
}
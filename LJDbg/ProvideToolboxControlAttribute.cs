using Microsoft.VisualStudio.Shell;
using System;
using System.Globalization;
using System.Runtime.InteropServices;

namespace LJDbg
{
    [AttributeUsage(AttributeTargets.Class, AllowMultiple = false, Inherited = true)]
    [ComVisible(false)]
    public sealed class ProvideToolboxControlAttribute : RegistrationAttribute
    {
        private const string ToolboxControlsInstallerPath = "ToolboxControlsInstaller";
        private readonly string name;
        private readonly bool areWPFControls;

        public ProvideToolboxControlAttribute(string name, bool areWPFControls)
        {
            if (name == null)
            {
                throw new ArgumentNullException(nameof(name));
            }

            this.name = name;
            this.areWPFControls = areWPFControls;
        }

        public override void Register(RegistrationContext context)
        {
            if (context == null)
            {
                throw new ArgumentNullException(nameof(context));
            }

            using (Key key = context.CreateKey(string.Format(CultureInfo.InvariantCulture, "{0}\\{1}",
                                                             ToolboxControlsInstallerPath,
                                                             context.ComponentType.Assembly.FullName)))
            {
                key.SetValue(string.Empty, this.name);
                key.SetValue("Codebase", context.CodeBase);
                if (this.areWPFControls)
                {
                    key.SetValue("WPFControls", "1");
                }
            }
        }

        public override void Unregister(RegistrationContext context)
        {
            if (context != null)
            {
                context.RemoveKey(string.Format(CultureInfo.InvariantCulture, "{0}\\{1}",
                                                             ToolboxControlsInstallerPath,
                                                             context.ComponentType.Assembly.FullName));
            }
        }
    }
}

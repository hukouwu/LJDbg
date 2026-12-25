using EnvDTE80;
using System.Collections.Generic;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using EnvDTEExpression = EnvDTE.Expression;

namespace LJDbg
{
    public partial class RegisterViewerControl : UserControl
    {
        private int _fontSize = 12;
        private Dictionary<string, string> _previousRegisterData = new Dictionary<string, string>();

        public RegisterViewerControl()
        {
            this.InitializeComponent();
            LoadConfs();
            RegText.FontSize = _fontSize;
            RegText.Document.FontSize = _fontSize;

            this.Loaded += (s, e) =>
            {
                if (LJEntry.Instance != null)
                {
                    LJEntry.Instance.LJRegUpdated += OnGlobalBreakHit;
                    Debug.WriteLine(">>> Subscribed to LJRegUpdated");
                }
            };
            this.Unloaded += (s, e) =>
            {
                if (LJEntry.Instance != null)
                {
                    LJEntry.Instance.LJRegUpdated -= OnGlobalBreakHit;
                    Debug.WriteLine(">>> Unsubscribed from LJRegUpdated");
                }
                SaveConfs();
            };
        }
        private void SaveConfs()
        {
            LJEntry.setConfParam("LJREG", _fontSize.ToString());
        }
        private void LoadConfs()
        {
            string str = LJEntry.getConfParam("LJREG");
            if (str != "")
            {
                _fontSize = int.Parse(str);
            }
        }

        private void IncreaseFontSize_Click(object sender, RoutedEventArgs e)
        {
            AdjustFontSize(1);
        }

        private void DecreaseFontSize_Click(object sender, RoutedEventArgs e)
        {
            AdjustFontSize(-1);
        }
        private void AdjustFontSize(int amount)
        {
            _fontSize = _fontSize + amount;
            RegText.FontSize = _fontSize;
            RegText.Document.FontSize = _fontSize;
        }

        private void OnGlobalBreakHit(object sender, System.EventArgs e)
        {
            Debug.WriteLine(">>> reg OnGlobalBreakHit!");
            Dispatcher.Invoke(() =>
            {
                Microsoft.VisualStudio.Shell.ThreadHelper.ThrowIfNotOnUIThread();
                DTE2 dte = LJEntry.DTEInstance;
                uint currentProcessId = 0;
                if (dte?.Debugger?.CurrentProcess != null)
                {
                    currentProcessId = (uint)dte.Debugger.CurrentProcess.ProcessID;
                }
                if (currentProcessId == 0) return;

                // 获取寄存器并标记相对上次暂停时发生变化的值。
                Dictionary<string, string> regValue = new Dictionary<string, string>();
                FlowDocument document = new FlowDocument { PagePadding = new Thickness(0), FontSize = _fontSize };
                Paragraph paragraph = new Paragraph { Margin = new Thickness(0) };

                string[] registerNames1 = { "@RAX", "@RBX", "@RCX", "@RDX", "@RSI", "@RDI",
                    "@R8", "@R9", "@R10", "@R11", "@R12", "@R13", "@R14", "@R15",
                    "@RIP", "@RSP", "@RBP"
                };
                GetRegVal(dte, registerNames1, paragraph, regValue, "X16");

                string[] registerNames2 = { "@EFL" };
                GetRegVal(dte, registerNames2, paragraph, regValue, "X8");

                paragraph.Inlines.Add(new LineBreak());
                string[] registerNames3 = { "@MM0", "@MM1", "@MM2", "@MM3", "@MM4", "@MM5", "@MM6", "@MM7" };
                GetRegVal(dte, registerNames3, paragraph, regValue, "X16");

                document.Blocks.Add(paragraph);
                RegText.Document = document;
                _previousRegisterData = regValue;
            });
        }

        private void GetRegVal(DTE2 dte, string[] registerNames, Paragraph paragraph, Dictionary<string, string> regValue, string fmt)
        {
            foreach (string name in registerNames)
            {
                EnvDTEExpression expr = dte.Debugger.GetExpression(name, false, 1000);
                if (expr.IsValidValue)
                {
                    string valueFmtStr = long.Parse(expr.Value).ToString(fmt);
                    regValue.Add(name, valueFmtStr);

                    paragraph.Inlines.Add(new Run(name.Substring(1) + "="));
                    Run valueRun = new Run(valueFmtStr);
                    if (_previousRegisterData.TryGetValue(name, out string previousValue) && previousValue != valueFmtStr)
                    {
                        valueRun.Foreground = new SolidColorBrush(Color.FromRgb(0xD6, 0x22, 0x22));
                    }
                    paragraph.Inlines.Add(valueRun);
                    paragraph.Inlines.Add(new Run(" "));
                }
                else
                {
                    Debug.WriteLine($"无法读取寄存器 {name}");
                }
            }
        }
    }
}
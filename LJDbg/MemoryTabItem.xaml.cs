using EnvDTE;
using EnvDTE80;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using EnvDTEExpression = EnvDTE.Expression;


namespace LJDbg
{
    public partial class MemoryTabItem : UserControl
    {
        private static readonly Regex HexExtractor = new Regex(@"^\s*(0x)?([0-9a-fA-F]+)", RegexOptions.Compiled | RegexOptions.IgnoreCase);
        private Dictionary<string, string> _previousMemoryData = new Dictionary<string, string>();
        public ObservableCollection<MemoryLine> MemoryLines { get; set; } = new ObservableCollection<MemoryLine>();

        public MemoryTabItem()
        {
            InitializeComponent();
            this.DataContext = this;
        }

        public void SetAddress(string addr)
        {
            AddressTextBox.Text = addr;
        }
        public void SetSize(int size)
        {
            SizeTextBox.Text = size.ToString();
        }
        public string GetCurrentAddress()
        {
            return AddressTextBox.Text;
        }
        public int GetCurrentSize()
        {
            if (int.TryParse(SizeTextBox.Text, out int s)) return s;
            return 8;
        }

        public void RefreshIfValid()
        {
            LJReadMemory(null, null);
        }

        public void LJReadMemory(object sender, RoutedEventArgs e)
        {
            int size = 8;
            string sizeText = SizeTextBox.Text.Trim();
            if (!string.IsNullOrEmpty(sizeText))
            {
                if (!int.TryParse(sizeText, out size) || size <= 0)
                {
                    MemoryLines.Clear();
                    MemoryLines.Add(new MemoryLine { Address = "err", Data = "无效的大小输入。请输入一个正整数。" });
                    return;
                }
            }

            string inputText = AddressTextBox.Text.Trim();
            if (string.IsNullOrEmpty(inputText)) return;
            string[] parts = inputText.Split(';');

            string begAddressStr = "0x0";
            if (parts.Length > 0)
            {
                begAddressStr = parts[0].Trim();
            }
            string endAddressStr = "0x0";
            if (parts.Length > 1 && parts[1].Trim() != "")
            {
                endAddressStr = parts[1].Trim();
            }
            string lengthStr = "";
            if (parts.Length > 2 && parts[2].Trim() != "")
            {
                lengthStr = parts[2].Trim();
            }

            try
            {
                ulong begAddress = ParseHexAddress(begAddressStr);
                ulong endAddress = ParseHexAddress(endAddressStr);
                int dlen = 0;
                if (endAddress > begAddress)
                {
                    dlen = (int)(endAddress - begAddress);
                }

                int length = size;
                if (dlen > 0)
                {
                    length = dlen;
                }

                if (lengthStr != "")
                {
                    int ulen = (int)ParseHexAddress(lengthStr);
                    ulen = ulen * size;
                    if (ulen < length)
                    {
                        length = ulen;
                    }
                }

                // 调用读取内存
                LJEntry.Instance?.RequestMemoryRead(begAddress, length, size, UpdateContentList);
            }
            catch (Exception ex)
            {
                MemoryLines.Clear();
                MemoryLines.Add(new MemoryLine { Address = "err", Data = $"{ex.Message}\n堆栈: {ex.StackTrace}" });
            }
        }

        private ulong ParseHexAddress(string input)
        {
            input = input.Trim();
            if (input == "")
            {
                return 0;
            }

            DTE2 dte = LJEntry._dte;

            if (input.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
            {
                Match match = HexExtractor.Match(input);
                if (match.Success)
                {
                    string cleanHex = match.Groups[2].Value;
                    return Convert.ToUInt64(cleanHex, 16);
                }

                return 0;
            }
            else if (ulong.TryParse(input, out ulong result))
            {
                return result;
            }
            else
            {
                if (dte == null || dte.Debugger == null || !dte.Debugger.CurrentMode.Equals(dbgDebugMode.dbgBreakMode))
                {
                    MemoryLines.Clear();
                    MemoryLines.Add(new MemoryLine { Address = "err", Data = "请在调试中断模式下使用变量地址查询。" });
                    return 0;
                }

                string varName = input;

                EnvDTEExpression expr = dte.Debugger.GetExpression($"{varName}", true, 100);

                if (expr.IsValidValue)
                {
                    string addrStr = expr.Value;
                    Match match = HexExtractor.Match(addrStr);
                    if (match.Success)
                    {
                        string cleanHexFlag = match.Groups[1].Value;
                        string cleanHex = match.Groups[2].Value;
                        if (cleanHexFlag == "0x")
                        {
                            return Convert.ToUInt64(cleanHex, 16);
                        }
                        return Convert.ToUInt64(cleanHex, 10);
                    }

                    return 0;
                }
                else
                {
                    MemoryLines.Clear();
                    MemoryLines.Add(new MemoryLine { Address = "err", Data = $"无法解析变量 '{varName}'。" });
                    return 0;
                }
            }
        }

        // 用于从外部更新 UI 内容的回调
        public void UpdateContentList(List<KeyValuePair<string, string>> dataList)
        {
            Debug.WriteLine(">>> UpdateContentList!");
            // 确保在 UI 线程执行
            Dispatcher.Invoke(() =>
            {
                Dictionary<string, string> newDataMap = new Dictionary<string, string>();
                var newLines = new List<MemoryLine>();
                foreach (var line in dataList)
                {
                    newDataMap[line.Key] = line.Value;
                    newLines.Add(new MemoryLine
                    {
                        Address = line.Key,
                        Data = line.Value,
                        IsChanged = false
                    });
                }

                foreach (var newLine in newLines)
                {
                    if (_previousMemoryData.ContainsKey(newLine.Address))
                    {
                        if (_previousMemoryData[newLine.Address] != newLine.Data)
                        {
                            newLine.IsChanged = true;
                        }
                    }
                    else
                    {
                        newLine.IsChanged = true;
                    }
                }

                MemoryLines.Clear();
                foreach (var line in newLines)
                {
                    MemoryLines.Add(line);
                }

                _previousMemoryData = newDataMap;
            });
        }

        private void AddressTextBox_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter)
            {
                LJReadMemory(sender, new RoutedEventArgs());

                // 标记事件已处理，防止 beep 声或其他默认行为
                e.Handled = true;
            }
        }
        private void MemoryListView_KeyDown(object sender, KeyEventArgs e)
        {
            if ((Keyboard.Modifiers & ModifierKeys.Control) == ModifierKeys.Control && e.Key == Key.C)
            {
                ListView listView = sender as ListView;
                if (listView == null || listView.SelectedItems.Count == 0)
                {
                    return;
                }

                StringBuilder sb = new StringBuilder();
                foreach(var listItem in listView.SelectedItems)
                {
                    if (listItem is MemoryLine line)
                    {
                        // 格式化为：地址: 数据
                        sb.AppendLine($"{line.Address}:{line.Data}");
                    }
                    else
                    {
                        sb.AppendLine(listItem.ToString());
                    }
                }
                Clipboard.SetText(sb.ToString());

                e.Handled = true;
            }
        }

    }
}

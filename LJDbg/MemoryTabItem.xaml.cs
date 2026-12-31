using EnvDTE;
using EnvDTE80;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using EnvDTEExpression = EnvDTE.Expression;


namespace LJDbg
{
    public partial class MemoryTabItem : UserControl
    {
        private static readonly Regex HexExtractor = new Regex(@"^\s*(0x)?([0-9a-fA-F]+)", RegexOptions.Compiled | RegexOptions.IgnoreCase);
        private Dictionary<ulong, string> _previousMemoryData = new Dictionary<ulong, string>();
        public ObservableCollection<MemoryLine> MemoryLines { get; set; } = new ObservableCollection<MemoryLine>();
        private ulong focusAddress = 0;
        public MemoryViewerControl Viewer { get; set; }

        public MemoryTabItem()
        {
            InitializeComponent();
            this.DataContext = this;
        }

        public void SetAddress(string addr)
        {
            AddressTextBox.Text = addr;
        }
        public void SetSize(string size)
        {
            SizeTextBox.Text = size;
        }
        public string GetCurrentAddress()
        {
            return AddressTextBox.Text;
        }
        public string GetCurrentSize()
        {
            return SizeTextBox.Text;
        }

        public void RefreshIfValid()
        {
            LJReadMemory(null, null);
        }

        public void LJReadMemory(object sender, RoutedEventArgs e)
        {
            int valSize = 8;
            int addSize = 8;
            string sizeText = SizeTextBox.Text.Trim();
            if (!string.IsNullOrEmpty(sizeText))
            {
                string[] sizeParts = sizeText.Split(';');
                if (!int.TryParse(sizeParts[0], out valSize) || valSize <= 0)
                {
                    MemoryLines.Clear();
                    MemoryLines.Add(new MemoryLine { Address = 0, AddressHex = "err", Data = "无效的值大小输入。请输入一个正整数。" });
                    return;
                }
                if (sizeParts.Length > 1 && !string.IsNullOrEmpty(sizeParts[1]))
                {
                    if (!int.TryParse(sizeParts[1], out addSize) || addSize <= 0)
                    {
                        MemoryLines.Clear();
                        MemoryLines.Add(new MemoryLine { Address = 0, AddressHex = "err", Data = "无效的地址大小输入。请输入一个正整数。" });
                        return;
                    }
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
            string focusAddressStr = endAddressStr;
            if (parts.Length > 3)
            {
                focusAddressStr = parts[3].Trim();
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

                int length = -1;
                if (dlen > 0)
                {
                    length = dlen;
                }

                if (lengthStr != "")
                {
                    int ulen = (int)ParseHexAddress(lengthStr);
                    ulen = ulen * valSize;
                    if (length < 0 || ulen < length)
                    {
                        length = ulen;
                    }
                }
                if (length < 0)
                {
                    length = valSize;
                }

                focusAddress = ParseHexAddress(focusAddressStr);

                // 调用读取内存
                RequestMemoryRead(begAddress, length, valSize, addSize * 2, UpdateContentList);
            }
            catch (Exception ex)
            {
                MemoryLines.Clear();
                MemoryLines.Add(new MemoryLine { Address = 0, AddressHex = "err", Data = $"{ex.Message}\n堆栈: {ex.StackTrace}" });
            }
        }

        public void RequestMemoryRead(ulong begAddress, int length, int size, int addSize, Action<List<Tuple<ulong, string, string>>> callback)
        {
            Task.Run(() =>
            {
                List<Tuple<ulong, string, string>> dataList = ReadMemoryInternal(begAddress, length, size, addSize);
                callback?.Invoke(dataList);
            });
        }
        private static List<Tuple<ulong, string, string>> ReadMemoryInternal(ulong begAddress, int length, int size, int addSize)
        {
            DTE2 dte = LJEntry.DTEInstance;
            uint currentProcessId = 0;
            if (dte?.Debugger?.CurrentProcess != null)
            {
                currentProcessId = (uint)dte.Debugger.CurrentProcess.ProcessID;
            }
            else
            {
                return new List<Tuple<ulong, string, string>> { new Tuple<ulong, string, string>(0, "err", "未检测到正在调试的进程。请先在实验性实例中启动调试并命中断点。") };
            }

            IntPtr hProcess = NativeMethods.OpenProcess(
                NativeMethods.PROCESS_VM_READ | NativeMethods.PROCESS_QUERY_INFORMATION,
                false,
                currentProcessId);

            if (hProcess == IntPtr.Zero)
            {
                return new List<Tuple<ulong, string, string>> { new Tuple<ulong, string, string>(0, "err", "无法打开进程。权限不足或进程已退出。") };
            }

            try
            {
                List<Tuple<ulong, string, string>> dataList = new List<Tuple<ulong, string, string>>();

                byte[] buffer = new byte[length];
                IntPtr bytesReadPtr;
                bool success = NativeMethods.ReadProcessMemory(
                    hProcess,
                    (IntPtr)begAddress,
                    buffer,
                    (uint)length,
                    out bytesReadPtr);

                int bytesReadLen = bytesReadPtr.ToInt32();

                if (success && bytesReadLen > 0)
                {
                    //dataList.Add(new KeyValuePair<ulong, string>(0, $"0x{begAddress:X}"));
                    bool isLE = BitConverter.IsLittleEndian;
                    if (size < 0)
                    {
                        size = -size;
                        isLE = !isLE;
                    }

                    int bytesPerLine = size;
                    if (isLE)
                    {
                        for (int i = 0; i < bytesReadLen; i += bytesPerLine)
                        {
                            // 计算当前行的起始地址
                            ulong currentAddr = begAddress + (ulong)i;

                            string hexBytes = "";
                            for (int j = bytesPerLine - 1; j >= 0; j--)
                            {
                                if (i + j < bytesReadLen)
                                {
                                    hexBytes += $"{buffer[i + j]:X2}";
                                }
                                else
                                {
                                    hexBytes += "  "; // 填充空格以保持对齐
                                }
                            }

                            string addressHex = currentAddr.ToString("X16").Substring(16 - addSize);
                            // 格式: 地址 + 空格 + 字节内容
                            dataList.Add(new Tuple<ulong, string, string>(currentAddr, addressHex, $"{hexBytes.Trim()}"));
                        }
                    } else
                    {
                        for (int i = 0; i < bytesReadLen; i += bytesPerLine)
                        {
                            // 计算当前行的起始地址
                            ulong currentAddr = begAddress + (ulong)i;

                            string hexBytes = "";
                            for (int j = 0; j < bytesPerLine; j++)
                            {
                                if (i + j < bytesReadLen)
                                {
                                    hexBytes += $"{buffer[i + j]:X2}";
                                }
                                else
                                {
                                    hexBytes += "  "; // 填充空格以保持对齐
                                }
                            }

                            string addressHex = currentAddr.ToString("X16").Substring(16 - addSize);
                            // 格式: 地址 + 空格 + 字节内容
                            dataList.Add(new Tuple<ulong, string, string>(currentAddr, addressHex, $"{hexBytes.Trim()}"));
                        }
                    }

                    return dataList;
                }
                else
                {
                    return new List<Tuple<ulong, string, string>> { new Tuple<ulong, string, string>(0, "err", "读取内存失败。地址可能无效或不可访问。") };
                }
            }
            finally
            {
                NativeMethods.CloseHandle(hProcess);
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
                    MemoryLines.Add(new MemoryLine { Address = 0, AddressHex = "err", Data = "请在调试中断模式下使用变量地址查询。" });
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
                    MemoryLines.Add(new MemoryLine { Address = 0, AddressHex = "err", Data = $"无法解析变量 '{varName}'。" });
                    return 0;
                }
            }
        }

        // 用于从外部更新 UI 内容的回调
        public void UpdateContentList(List<Tuple<ulong, string, string>> dataList)
        {
            Debug.WriteLine(">>> UpdateContentList!");
            // 确保在 UI 线程执行
            Dispatcher.Invoke(() =>
            {
                Dictionary<ulong, string> newDataMap = new Dictionary<ulong, string>();
                var newLines = new List<MemoryLine>();
                foreach (var line in dataList)
                {
                    newDataMap[line.Item1] = line.Item3;
                    newLines.Add(new MemoryLine()
                    {
                        Address = line.Item1,
                        AddressHex = line.Item2,
                        Data = line.Item3,
                        IsChanged = false,
                        IsFocus  = false
                    });
                }

                MemoryLine focusLine = null;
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
                    if (focusAddress == newLine.Address)
                    {
                        newLine.IsFocus = true;
                        focusLine = newLine;
                    }
                }

                MemoryLines.Clear();
                foreach (var line in newLines)
                {
                    MemoryLines.Add(line);
                }
                if (Viewer.ShowFocus && focusLine != null)
                {
                    MemoryListView.ScrollIntoView(focusLine);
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
                if (Keyboard.FocusedElement is TextBox textBox && textBox.SelectionLength > 0)
                {
                    return;
                }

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
                        sb.AppendLine($"{line.Address:X}:{line.Data}");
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

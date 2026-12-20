using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.IO;
using System.Text;

namespace LJDbg
{
    public partial class MemoryViewerControl : UserControl
    {
        private List<MemoryTabItem> _panels = new List<MemoryTabItem>();
        private string configFilePath;

        public MemoryViewerControl()
        {
            Debug.WriteLine(">>> MemoryViewerControl InitializeComponent!");
            InitializeComponent();

            var dte = LJEntry._dte;
            configFilePath = Path.GetDirectoryName(dte.Solution.FullName);
            configFilePath = Path.Combine(configFilePath, "lj_view_panels.txt");

            LoadPanelStates();
            if (_panels.Count == 0)
            {
                AddNewPanel();
            }

            this.Loaded += (s, e) =>
            {
                if (LJEntry.Instance != null)
                {
                    LJEntry.Instance.LJMemUpdated += OnGlobalBreakHit;
                    Debug.WriteLine(">>> Subscribed to LJMemUpdated");
                }
            };
            this.Unloaded += (s, e) =>
            {
                if (LJEntry.Instance != null)
                {
                    LJEntry.Instance.LJMemUpdated -= OnGlobalBreakHit;
                    Debug.WriteLine(">>> Unsubscribed from LJMemUpdated");
                }
                SavePanelStates();
            };
        }

        private void SavePanelStates()
        {
            try
            {
                StringBuilder sb = new StringBuilder();
                foreach (var panel in _panels)
                {
                    sb.Append(panel.GetCurrentSize() + ":" + panel.GetCurrentAddress() + ":" + panel.FontSize + "|");
                }
                if (sb.Length > 0)
                {
                    sb.Remove(sb.Length - 1, 1);
                }

                Directory.CreateDirectory(Path.GetDirectoryName(configFilePath));
                File.WriteAllText(configFilePath, sb.ToString());
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Save failed: {ex.Message}");
            }
        }
        private void LoadPanelStates()
        {
            try
            {
                if (File.Exists(configFilePath))
                {
                    string str = File.ReadAllText(configFilePath);
                    if (str.Length == 0)
                    {
                        return;
                    }

                    string[] strArr = str.Split('|');
                    foreach (var item in strArr)
                    {
                        string[] parts = item.Split(':');
                        if (parts.Length >= 2)
                        {
                            int size = int.Parse(parts[0].Trim());
                            string address = parts[1].Trim();
                            int fontSize = parts.Length > 2 ? int.Parse(parts[2].Trim()) : 12;
                            AddNewPanel(address, size, fontSize);
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Load failed: {ex.Message}");
            }
        }

        private void AddPanel_Click(object sender, RoutedEventArgs e)
        {
            AddNewPanel();
        }
        private void RemoveLastPanel_Click(object sender, RoutedEventArgs e)
        {
            if (_panels.Count > 1) // 至少保留一个
            {
                RemovePanel(_panels.Count - 1);
            }
        }
        private void FontResizeU_Click(object sender, RoutedEventArgs e)
        {
            foreach (MemoryTabItem panel in _panels)
            {
                panel.FontSize = panel.FontSize + 1;
            }
        }
        private void FontResizeD_Click(object sender, RoutedEventArgs e)
        {
            foreach (MemoryTabItem panel in _panels)
            {
                panel.FontSize = panel.FontSize - 1;
            }
        }

        private void AddNewPanel(string address = "", int size = 8, int fontSize = 0)
        {
            if (fontSize <= 0)
            {
                fontSize = 12;
                if (_panels.Count > 0)
                {
                    fontSize = (int)_panels[0].FontSize;
                }
            }
            // 1. 创建新的列定义
            var newCol = new ColumnDefinition() { Width = new GridLength(1, GridUnitType.Star) };
            DynamicGrid.ColumnDefinitions.Add(newCol);

            // 2. 创建新的控件实例
            var newPanel = new MemoryTabItem();
            newPanel.FontSize = fontSize;
            if (!string.IsNullOrEmpty(address))
            {
                newPanel.SetAddress(address);
                newPanel.SetSize(size);
            }

            Grid.SetColumn(newPanel, _panels.Count);
            DynamicGrid.Children.Add(newPanel);
            _panels.Add(newPanel);
        }

        private void RemovePanel(int index)
        {
            if (index < 0 || index >= _panels.Count) return;

            var panelToRemove = _panels[index];
            DynamicGrid.Children.Remove(panelToRemove);
            DynamicGrid.ColumnDefinitions.RemoveAt(index);

            for (int i = index; i < _panels.Count - 1; i++)
            {
                Grid.SetColumn(_panels[i + 1], i);
            }

            _panels.RemoveAt(index);
        }

        private void OnGlobalBreakHit(object sender, System.EventArgs e)
        {
            Debug.WriteLine(">>> OnGlobalBreakHit!");
            Dispatcher.Invoke(() =>
            {
                foreach (MemoryTabItem panel in _panels)
                {
                    panel.RefreshIfValid();
                }
            });
        }

        
    }
}
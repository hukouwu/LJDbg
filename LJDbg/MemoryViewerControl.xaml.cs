using System.Collections.Generic;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Text;
using System.Windows.Media;

namespace LJDbg
{
    public partial class MemoryViewerControl : UserControl
    {
        private List<MemoryTabItem> _panels = new List<MemoryTabItem>();

        private bool _showFocus = true;
        public bool ShowFocus => _showFocus;

        public MemoryViewerControl()
        {
            Debug.WriteLine(">>> MemoryViewerControl InitializeComponent!");
            InitializeComponent();
            UpdateFocusButtonBackground();

            LoadConfs();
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
                SaveConfs();
            };
        }

        private void SaveConfs()
        {
            StringBuilder sb = new StringBuilder();
            foreach (var panel in _panels)
            {
                sb.Append(panel.GetCurrentSize() + "|" + panel.GetCurrentAddress() + "|" + panel.FontSize + "、");
            }
            if (sb.Length > 0)
            {
                sb.Remove(sb.Length - 1, 1);
            }

            LJEntry.setConfParam("LJMEM", sb.ToString());
        }
        private void LoadConfs()
        {
            string str = LJEntry.getConfParam("LJMEM");
            if (str != "")
            {
                string[] strArr = str.Split('、');
                foreach (var item in strArr)
                {
                    string[] parts = item.Split('|');
                    if (parts.Length >= 2)
                    {
                        string size = parts[0].Trim();
                        string address = parts[1].Trim();
                        int fontSize = parts.Length > 2 ? int.Parse(parts[2].Trim()) : 12;
                        AddNewPanel(address, size, fontSize);
                    }
                }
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
        private void Focus_Click(object sender, RoutedEventArgs e)
        {
            _showFocus = !_showFocus;
            UpdateFocusButtonBackground();
        }
        private void UpdateFocusButtonBackground()
        {
            FocusButton.Foreground = _showFocus
                ? Brushes.Green
                : new SolidColorBrush(Color.FromArgb(0xFF, 0xD4, 0xD4, 0xD4));
        }

        private void AddNewPanel(string address = "", string size = "8;8", int fontSize = 0)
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
            var newPanel = new MemoryTabItem { Viewer = this };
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
            Debug.WriteLine(">>> mem OnGlobalBreakHit!");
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
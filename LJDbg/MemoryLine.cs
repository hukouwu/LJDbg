using System.ComponentModel;
using System.Windows.Media;

namespace LJDbg
{
    public class MemoryLine : INotifyPropertyChanged
    {
        private string _address;
        private string _data;
        private bool _isChanged;

        public string Address
        {
            get => _address;
            set { _address = value; OnPropertyChanged(nameof(Address)); }
        }

        public string Data
        {
            get => _data;
            set
            {
                _data = value;
                OnPropertyChanged(nameof(Data));
            }
        }

        // 控制前景色：如果为 true，显示红色；否则显示默认颜色
        public bool IsChanged
        {
            get => _isChanged;
            set
            {
                _isChanged = value;
                OnPropertyChanged(nameof(IsChanged));
                OnPropertyChanged(nameof(TextBrush));
            }
        }

        public Brush TextBrush => _isChanged ? new SolidColorBrush(Color.FromRgb(0xD6, 0x22, 0x22)) : new SolidColorBrush(Color.FromRgb(0xD4, 0xD4, 0xD4));

        public event PropertyChangedEventHandler PropertyChanged;
        protected void OnPropertyChanged(string name)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
        }
    }
}
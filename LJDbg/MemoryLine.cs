using System.ComponentModel;
using System.Windows.Media;

namespace LJDbg
{
    public class MemoryLine : INotifyPropertyChanged
    {
        private ulong _address;
        private string _addressHex;
        private string _data;
        private bool _isChanged;
        private bool _isFocus;

        public ulong Address
        {
            get => _address;
            set {
                _address = value;
                OnPropertyChanged(nameof(Address));
            }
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

        public bool IsFocus
        {
            get => _isFocus;
            set
            {
                _isFocus = value;
                OnPropertyChanged(nameof(IsFocus));
                OnPropertyChanged(nameof(BackBrush));
            }
        }

        public Brush TextBrush => _isChanged ? new SolidColorBrush(Color.FromRgb(0xD6, 0x22, 0x22)) 
                                             : new SolidColorBrush(Color.FromRgb(0xD4, 0xD4, 0xD4));
        public Brush BackBrush => _isFocus ? new SolidColorBrush(Color.FromArgb(50, 0xF0, 0xD0, 0x20))
                                           : Brushes.Transparent;

        public string AddressHex
        {
            get => _addressHex;
            set
            {
                _addressHex = value;
                OnPropertyChanged(nameof(AddressHex));
            }
        }

        public event PropertyChangedEventHandler PropertyChanged;
        protected void OnPropertyChanged(string name)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
        }
    }
}
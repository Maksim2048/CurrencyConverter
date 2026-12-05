using CurrencyConverter.Models;
using CurrencyConverter.Services;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows.Input;

namespace CurrencyConverter.ViewModels
{
    public class MainViewModel : INotifyPropertyChanged
    {
        private readonly CurrencyService _currencyService;
        private CurrencyData? _currentRates;
        private bool _isUpdatingFromAmount = false;
        private bool _isUpdatingToAmount = false;

        // Выбранная дата для курсов
        private DateTime _selectedDate = DateTime.Today;
        public DateTime SelectedDate
        {
            get => _selectedDate;
            set
            {
                if (_selectedDate != value)
                {
                    _selectedDate = value;
                    OnPropertyChanged();
                    _ = LoadCurrencyRatesAsync(); // При изменении даты загружаем новые курсы
                }
            }
        }

        private decimal _fromAmount = 100;
        public decimal FromAmount
        {
            get => _fromAmount;
            set
            {
                if (_fromAmount != value)
                {
                    _fromAmount = value;
                    OnPropertyChanged();

                    if (!_isUpdatingFromAmount && !_isUpdatingToAmount)
                    {
                        ConvertFromAmount_To_ToAmount();
                    }
                }
            }
        }

        private decimal _toAmount;

        public decimal ToAmount
        {
            get => _toAmount;
            set
            {
                if (_toAmount != value)
                {
                    _toAmount = value;
                    OnPropertyChanged();

                    if (!_isUpdatingFromAmount && !_isUpdatingToAmount)
                    {
                        ConvertToAmount_To_FromAmount();
                    }
                }
            }
        }
        //// Сумма в исходной валюте
        //private decimal _fromAmount = 100;
        //public decimal FromAmount
        //{
        //    get => _fromAmount;
        //    set
        //    {
        //        if (_fromAmount != value && !_isUpdatingFromAmount)
        //        {
        //            _fromAmount = value;
        //            OnPropertyChanged();
        //            ConvertFromAmount_To_ToAmount();
        //        }
        //    }
        //}

        //// Сумма в целевой валюте
        //private decimal _toAmount;
        //public decimal ToAmount
        //{
        //    get => _toAmount;
        //    set
        //    {
        //        if (_toAmount != value && !_isUpdatingToAmount)
        //        {
        //            _toAmount = value;
        //            OnPropertyChanged();
        //            ConvertToAmount_To_FromAmount();
        //        }
        //    }
        //}

        // Подсказка о дате
        private string _dateHint = string.Empty;
        public string DateHint
        {
            get => _dateHint;
            set
            {
                if (_dateHint != value)
                {
                    _dateHint = value;
                    OnPropertyChanged();
                }
            }
        }

        // Индикатор загрузки
        private bool _isLoading;
        public bool IsLoading
        {
            get => _isLoading;
            set
            {
                if (_isLoading != value)
                {
                    _isLoading = value;
                    OnPropertyChanged();
                }
            }
        }

        // Коллекция всех валют
        public ObservableCollection<CurrencyItem> Currencies { get; } = new();

        // Выбранная исходная валюта
        private CurrencyItem? _selectedFromCurrency;
        public CurrencyItem? SelectedFromCurrency
        {
            get => _selectedFromCurrency;
            set
            {
                if (!Equals(_selectedFromCurrency, value))
                {
                    _selectedFromCurrency = value;
                    OnPropertyChanged();
                    ConvertFromAmount_To_ToAmount();
                    SaveSettings();
                }
            }
        }

        // Выбранная целевая валюта
        private CurrencyItem? _selectedToCurrency;
        public CurrencyItem? SelectedToCurrency
        {
            get => _selectedToCurrency;
            set
            {
                if (!Equals(_selectedToCurrency, value))
                {
                    _selectedToCurrency = value;
                    OnPropertyChanged();
                    ConvertFromAmount_To_ToAmount();
                    SaveSettings();
                }
            }
        }

        // Команды
        public ICommand SwapCurrenciesCommand { get; }

        public MainViewModel()
        {
            _currencyService = new CurrencyService();
            SwapCurrenciesCommand = new Command(SwapCurrencies);
            _ = InitializeAsync();
        }

        private async Task InitializeAsync()
        {
            // Добавляем российский рубль
            var rub = new CurrencyItem
            {
                CharCode = "RUB",
                Name = "Российский рубль",
                Nominal = 1,
                Value = 1,
                Previous = 1
            };

            if (!Currencies.Any(c => c.CharCode == "RUB"))
            {
                Currencies.Add(rub);
            }

            await LoadSettings();
            await LoadCurrencyRatesAsync();

            SelectedFromCurrency ??= Currencies.FirstOrDefault(c => c.CharCode == "RUB");
            SelectedToCurrency ??= Currencies.FirstOrDefault(c => c.CharCode == "USD");
        }

        private async Task LoadCurrencyRatesAsync()
        {
            if (IsLoading) return;

            IsLoading = true;
            DateHint = string.Empty;

            try
            {
                var result = await _currencyService.GetRatesAsync(SelectedDate); // получаем курсы через сервис
                _currentRates = result.response;

                if (_currentRates is not null)
                {
                    if (result.actualDate.Date != SelectedDate.Date)
                    {
                        DateHint = $"Курсы на {SelectedDate:dd.MM.yyyy} не найдены. " +
                                  $"Показаны курсы на {result.actualDate:dd.MM.yyyy}";
                    }

                    await UpdateCurrencies(_currentRates.Valute.Values);
                    ConvertFromAmount_To_ToAmount();
                    SaveSettings();
                }
                else
                {
                    DateHint = "Не удалось загрузить курсы.";
                }
            }
            catch (Exception ex)
            {
                DateHint = $"Ошибка: {ex.Message}";
                Console.WriteLine($"Ошибка загрузки: {ex}");
            }
            finally
            {
                IsLoading = false;
            }
        }

        private async Task UpdateCurrencies(IEnumerable<CurrencyItem> newCurrencies)
        {
            await MainThread.InvokeOnMainThreadAsync(() =>
            {
                var selectedFromCode = SelectedFromCurrency?.CharCode;
                var selectedToCode = SelectedToCurrency?.CharCode;

                Currencies.Clear();

                Currencies.Add(new CurrencyItem
                {
                    CharCode = "RUB",
                    Name = "Российский рубль",
                    Nominal = 1,
                    Value = 1,
                    Previous = 1
                });

                foreach (var currencyItem in newCurrencies.OrderBy(c => c.CharCode))
                {
                    Currencies.Add(currencyItem);
                }

                if (!string.IsNullOrEmpty(selectedFromCode))
                {
                    SelectedFromCurrency = Currencies.FirstOrDefault(c => c.CharCode == selectedFromCode);
                }

                if (!string.IsNullOrEmpty(selectedToCode))
                {
                    SelectedToCurrency = Currencies.FirstOrDefault(c => c.CharCode == selectedToCode);
                }

                SelectedFromCurrency ??= Currencies.FirstOrDefault(c => c.CharCode == "RUB");
                SelectedToCurrency ??= Currencies.FirstOrDefault(c => c.CharCode == "USD");
            });
        }

        private void ConvertFromAmount_To_ToAmount()
        {
            if (_isUpdatingFromAmount || _isUpdatingToAmount)
                return;

            if (SelectedFromCurrency == null ||
                SelectedToCurrency == null ||
                SelectedToCurrency.RatePerOne == 0)
            {
                return;
            }

            _isUpdatingToAmount = true;

            try
            {
                decimal amountInRubles =
                    FromAmount * SelectedFromCurrency.RatePerOne;

                decimal converted =
                    amountInRubles / SelectedToCurrency.RatePerOne;

                ToAmount = Math.Round(converted, 4);
            }
            finally
            {
                _isUpdatingToAmount = false;
            }
        }

        private void ConvertToAmount_To_FromAmount()
        {
            if (_isUpdatingFromAmount || _isUpdatingToAmount)
                return;

            if (SelectedFromCurrency == null ||
                SelectedToCurrency == null ||
                SelectedFromCurrency.RatePerOne == 0)
            {
                return;
            }

            _isUpdatingFromAmount = true;

            try
            {
                decimal amountInRubles =
                    ToAmount * SelectedToCurrency.RatePerOne;

                decimal converted =
                    amountInRubles / SelectedFromCurrency.RatePerOne;

                FromAmount = Math.Round(converted, 4);
            }
            finally
            {
                _isUpdatingFromAmount = false;
            }
        }
        //Конвертация из исходной валюты в целевую
        //private void ConvertFromAmount_To_ToAmount()
        //{
        //    if (_isUpdatingToAmount) return;

        //    if (SelectedFromCurrency is null || SelectedToCurrency is null || FromAmount <= 0)
        //    {
        //        _isUpdatingToAmount = true;
        //        ToAmount = 0;
        //        _isUpdatingToAmount = false;
        //        return;
        //    }

        //    var amountInRubles = FromAmount * SelectedFromCurrency.RatePerOne;
        //    var converted = amountInRubles / SelectedToCurrency.RatePerOne;

        //    _isUpdatingToAmount = true;
        //    ToAmount = Math.Round(converted, 4);
        //    _isUpdatingToAmount = false;
        //}

        //Конвертация из целевой валюты в исходную
        //private void ConvertToAmount_To_FromAmount()
        //{
        //    if (_isUpdatingFromAmount) return;

        //    if (SelectedFromCurrency is null || SelectedToCurrency is null || ToAmount <= 0)
        //    {
        //        _isUpdatingFromAmount = true;
        //        FromAmount = 0;
        //        _isUpdatingFromAmount = false;
        //        return;
        //    }

        //    Конвертируем из целевой в рубли, затем в исходную
        //   var amountInRubles = ToAmount * SelectedToCurrency.RatePerOne;
        //    var converted = amountInRubles / SelectedFromCurrency.RatePerOne;

        //    _isUpdatingFromAmount = true;
        //    FromAmount = Math.Round(converted, 4);
        //    _isUpdatingFromAmount = false;
        //}

        // Смена валют местами с обменом значений
        private void SwapCurrencies()
        {
            if (SelectedFromCurrency is not null && SelectedToCurrency is not null)
            {
                // Меняем валюты местами
                var tempCurrency = SelectedFromCurrency;
                SelectedFromCurrency = SelectedToCurrency;
                SelectedToCurrency = tempCurrency;

                // Меняем значения местами
                var tempAmount = FromAmount;
                FromAmount = ToAmount;
                ToAmount = tempAmount;
            }
        }

        private void SaveSettings()
        {
            try
            {
                Preferences.Set("SelectedDate", SelectedDate.ToString("yyyy-MM-dd"));
                Preferences.Set("FromAmount", FromAmount.ToString());
                Preferences.Set("FromCurrency", SelectedFromCurrency?.CharCode ?? "RUB");
                Preferences.Set("ToCurrency", SelectedToCurrency?.CharCode ?? "USD");
            }
            catch { }
        }

        private async Task LoadSettings()
        {
            try
            {
                await Task.Run(() =>
                {
                    var dateStr = Preferences.Get("SelectedDate", string.Empty);
                    if (!string.IsNullOrEmpty(dateStr) && DateTime.TryParse(dateStr, out var savedDate))
                    {
                        SelectedDate = savedDate;
                    }

                    var amountStr = Preferences.Get("FromAmount", "100");
                    if (decimal.TryParse(amountStr, out var savedAmount))
                    {
                        FromAmount = savedAmount;
                    }
                });
            }
            catch { }
        }

        public event PropertyChangedEventHandler? PropertyChanged;

        protected virtual void OnPropertyChanged([CallerMemberName] string? propertyName = null)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }
    }
}
using AutoCareDiray.Shared.Extensions.ExpenseCategoryEx;
using AutoCareDiray.Shared.Interface;
using AutoCareDiray.Shared.Models.ExpenseModel;
using AutoCareDiray.Shared.Models.SettignsModel;
using AutoCareDiray.Shared.Service.ResultService;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;

namespace AutoCareDiray.Shared.ViewModels.ExpenseViewModel
{
    public partial class CreateExpenseViewModel : BaseViewModel
    {
        private readonly IPreferencesService _preferencesService;
        private CancellationTokenSource _cts;
        private int _vehicleId = -1;
        private int _expenseId = -1;
        private bool _isInitialized = false;
        private bool _isUpdateMode = false;

     
        public ObservableCollection<string> Categories { get; } = new(
            Enum.GetValues<ExpenseCategory>().Select(c => c.GetExpenseCategoryName())
        );

        public ObservableCollection<string> CurrencyPicker { get; } = new ObservableCollection<string>(CurrencyList.GetListMoneySign());

        [ObservableProperty] private string titleFilled;
        [ObservableProperty] private decimal costFilled;
        [ObservableProperty] private DateTime dateExpenseSelected = DateTime.UtcNow;
        [ObservableProperty] private DateTime dateExpirationSelected = DateTime.UtcNow.AddYears(1);
        [ObservableProperty] private bool hasExpirationDate = false;
        [ObservableProperty] private string selectedCategory;
        [ObservableProperty] private string descriptionFilled;
        [ObservableProperty] private string statusMessage;
        [ObservableProperty] private string buttonName = "Сохранить";
        [ObservableProperty] private string selectedCurrencySign;

        public CreateExpenseViewModel(IDialogService dialog, IDataService data, INavigationService navigate,IPreferencesService pref)
            : base(dialog, data, navigate)
        {
            _cts = new CancellationTokenSource();
            _preferencesService = pref;
        }

        [RelayCommand]
        public async Task Initialize(IDictionary<string, object> query)
        {
            if (_isInitialized) return;

            if (query.TryGetValue("VehicleId", out var vehicleIdObj) && vehicleIdObj is int vehicleId)
            {
                _vehicleId = vehicleId;
                _isInitialized = true;
                SelectedCategory = Categories.FirstOrDefault();
            }
            else if (query.TryGetValue("ExpenseId", out var expenseIdObj) && expenseIdObj is int expenseId)
            {
                _expenseId = expenseId;
                _isInitialized = true;
                await LoadExpenseForUpdate();
            }

            SelectedCurrencySign = _preferencesService.GetDefaultMoneySign();
        }

        private async Task LoadExpenseForUpdate()
        {
            var result = await _dataService.GetRegularExpenseAsync(_expenseId, _cts.Token);

            if (result is not Result<RegularExpense> typedResult || typedResult.Data is null)
            {
                StatusMessage = result.ErrorMessage;
                return;
            }

            _isUpdateMode = true;
            ButtonName = "Обновить";

            var expense = typedResult.Data;
            _vehicleId = expense.VehicleId;
            TitleFilled = expense.Title;
            CostFilled = expense.Cost;
            DateExpenseSelected = expense.DateExpense;
            DescriptionFilled = expense.Description;
            SelectedCurrencySign = expense.CurrentCurrencySing;

            if (expense.ExpirationDate.HasValue)
            {
                HasExpirationDate = true;
                DateExpirationSelected = expense.ExpirationDate.Value;
            }
            else
            {
                HasExpirationDate = false;
            }

            SelectedCategory = expense.Category.GetExpenseCategoryName();
        }

        [RelayCommand]
        public async Task SaveExpense()
        {
            if (string.IsNullOrWhiteSpace(TitleFilled) || CostFilled <= 0)
            {
                StatusMessage = "Укажите название и стоимость";
                return;
            }

            StatusMessage = string.Empty;

            var selectedEnum = Enum.GetValues<ExpenseCategory>()
                .FirstOrDefault(c => c.GetExpenseCategoryName() == SelectedCategory, ExpenseCategory.Other);

            var expense = new RegularExpense
            {
                VehicleId = _vehicleId,
                Title = TitleFilled,
                Cost = CostFilled,
                DateExpense = DateExpenseSelected,
                Description = DescriptionFilled,
                Category = selectedEnum,
                CurrentCurrencySing = SelectedCurrencySign,
                ExpirationDate = HasExpirationDate ? DateExpirationSelected : null
            };

            Result result;
            if (_isUpdateMode)
            {
                expense.Id = _expenseId;
                result = await _dataService.UpdateRegularExpenseAsync(expense, _cts.Token);
            }
            else
            {
                result = await _dataService.CreateRegularExpenseAsync(expense, _cts.Token);
            }

            if (result.Success)
            {
                await _navigationService.GoToBack();
            }
            else
            {
                StatusMessage = result.ErrorMessage;
            }
        }
        [RelayCommand]
        private void SelectCategory(string? category)
        {
            if (string.IsNullOrEmpty(category) || SelectedCategory == category)
                return;

            SelectedCategory = category;
        }

        partial void OnSelectedCategoryChanged(string value)
        {
            if (value == ExpenseCategory.Insurance.GetExpenseCategoryName())
            {
                HasExpirationDate = true;
            }
            else if (value == ExpenseCategory.Fine.GetExpenseCategoryName() ||
                     value == ExpenseCategory.Wash.GetExpenseCategoryName())
            {
                HasExpirationDate = false;
            }
        }
    }
}
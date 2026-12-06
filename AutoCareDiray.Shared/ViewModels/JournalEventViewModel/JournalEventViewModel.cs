using AutoCareDiray.Shared.Extensions.EventTypeEx;
using AutoCareDiray.Shared.Extensions.ExpenseCategoryEx;
using AutoCareDiray.Shared.Extensions.RepairEx;
using AutoCareDiray.Shared.Extensions.StringEx;
using AutoCareDiray.Shared.Interface;
using AutoCareDiray.Shared.Models.ExpenseModel;
using AutoCareDiray.Shared.Models.Journal;
using AutoCareDiray.Shared.Models.RepairModel;
using AutoCareDiray.Shared.Models.VehicleModel;
using AutoCareDiray.Shared.Service.ResultService;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace AutoCareDiray.Shared.ViewModels.JournalEventViewModel
{
    public partial class JournalEventViewModel : BaseViewModel
    {
        #region Сервисы, константы и приватные поля

        private const string AllExpenseCategoriesText = "Все категории";

        private CancellationTokenSource _cts;
        private CancellationTokenSource _searchCts;
        private readonly IMainThreadService _mainThreadService;
        private readonly IPreferencesService _preferencesService;

        // Полный кэш всех событий выбранного автомобиля (для быстрого локального поиска и фильтрации)
        private List<TimelineEvent> _journalDB = new();

        // Отдельные списки категорий для каждого типа событий
        private readonly List<string> _repairCategories = new();
        private readonly List<string> _expenseCategories = new();

        #endregion

        #region Коллекции для UI

        public ObservableCollection<Vehicle> Vehicles { get; set; } = new();
        public ObservableCollection<TimelineEvent> JournalEvents { get; set; } = new();
        public ObservableCollection<string> EventTypes { get; set; } = new();

        // Единая коллекция для правого Picker'а (подставляются категории Ремонта или Расходов)
        public ObservableCollection<string> CurrentCategories { get; set; } = new();

        #endregion

        #region Observable-свойства (состояние фильтров и UI)

        [ObservableProperty] private Vehicle selectedVehicle;
        [ObservableProperty] private bool isEnableButtonCreate;
        [ObservableProperty] private bool isCategoryFilterVisible = false;
        [ObservableProperty] private bool isEventTypeFilterVisible = false;
        [ObservableProperty] private bool isSearchFilterVisible = false;

        [ObservableProperty] private string selectedEventType;
        [ObservableProperty] private string selectedCategory;
        [ObservableProperty] private string searchText;

        #endregion

        public JournalEventViewModel(
            IDialogService dialog,
            IDataService data,
            INavigationService navigate,
            IMainThreadService mainThread,
            IPreferencesService pref)
            : base(dialog, data, navigate)
        {
            _cts = new CancellationTokenSource();
            _mainThreadService = mainThread;
            _preferencesService = pref;
        }

        #region Обработчики изменений фильтров (Source Generator)

        async partial void OnSelectedVehicleChanged(Vehicle value)
        {
            if (value != null)
            {
                IsEnableButtonCreate = true;
                IsEventTypeFilterVisible = true;
                IsSearchFilterVisible = true;

                _preferencesService.SetVehicleId(value.Id);
                await InitilizeJournal();
            }
            else
            {
                IsEnableButtonCreate = false;
                IsEventTypeFilterVisible = false;
                IsCategoryFilterVisible = false;
                IsSearchFilterVisible = false;
                _journalDB.Clear();
                JournalEvents.Clear();
            }
        }

        partial void OnSearchTextChanged(string value)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                SearchJournal();
            }
        }

        partial void OnSelectedCategoryChanged(string value)
        {
            if (!IsCategoryFilterVisible && value == null) return;
            SearchJournal();
        }

        partial void OnSelectedEventTypeChanged(string value)
        {
            // Подбираем нужный список категорий под выбранный тип события
            if (value == EventType.Repair.GetTypeName())
            {
                SetCurrentCategories(_repairCategories);
                IsCategoryFilterVisible = true;
            }
            else if (value == EventType.Expense.GetTypeName())
            {
                SetCurrentCategories(_expenseCategories);
                IsCategoryFilterVisible = true;
            }
            else
            {
                // Для "Все события" и "Заправка" фильтр категорий скрываем
                IsCategoryFilterVisible = false;
                SelectedCategory = null;
            }

            SearchJournal();
        }

        #endregion

        #region Инициализация и загрузка журнала

        /// <summary>
        /// Загружает список автомобилей и один раз заполняет справочники фильтров.
        /// Вызывается при открытии страницы.
        /// </summary>
        [RelayCommand]
        public async Task Initilize()
        {
            SetSearchJournal();

            var result = await _dataService.GetListVehicleNameAsync(_cts.Token);
            if (result is Result<List<Vehicle>> resultVehicles && resultVehicles.Success && resultVehicles.Data != null)
            {

                Vehicles.Clear();
                foreach (var vehicle in resultVehicles.Data)
                {
                    Vehicles.Add(vehicle);
                }

                Vehicle current= new();
                // Если машина уже была выбрана ранее — обновляем её журнал (например, после возврата со страницы создания)
                if (Vehicles.Count < 2)
                {
                    current = Vehicles.FirstOrDefault();
                }
                else if (_preferencesService.GetDefaultVehicleId() != 0)
                {
                    int defaultVehicleId = _preferencesService.GetDefaultVehicleId();
                    current = Vehicles.FirstOrDefault(v => v.Id == defaultVehicleId);
                }

                if (current != null)
                {
                    SelectedVehicle = current;
                    await InitilizeJournal();
                }
            }
        }

        /// <summary>
        /// Загружает полные данные выбранного авто и собирает единую ленту из 3 типов:
        /// Ремонты (Repair), Заправки (Refill) и Прочие расходы (RegularExpense).
        /// </summary>
        private async Task InitilizeJournal()
        {
            if (SelectedVehicle == null) return;

            var result = await _dataService.GetFullVehicleAsync(SelectedVehicle.Id, _cts.Token);
            if (result is not Result<Vehicle> resultVehicle || !resultVehicle.Success || resultVehicle.Data == null)
                return;

            var vehicle = resultVehicle.Data;
            var events = new List<TimelineEvent>();

            // Резервный знак валюты для старых записей, в которых валюта не была сохранена
            string defaultCurrency = _preferencesService.GetDefaultMoneySign();

            // --- 1. РЕМОНТЫ ---
            if (vehicle.Repairs != null)
            {
                foreach (var repair in vehicle.Repairs)
                {
                    events.Add(new TimelineEvent
                    {
                        RecordId = repair.Id,
                        Type = EventType.Repair,
                        RepairCategory = repair.RepairType?.Category ?? RepairCategory.AllCategory,
                        Date = repair.DateRepair,
                        Title = repair.RepairType?.TitleRepair ?? "Ремонт",
                        Subtitle = repair.RepairType?.Category.GetDisplay(),
                        Mileage = $"{repair.CurrentMileage:N0} {vehicle.UnitDistance}",
                        Cost = repair.Cost,
                        CurrencySign = !string.IsNullOrWhiteSpace(repair.CurrentCurrencySing)
                            ? repair.CurrentCurrencySing
                            : defaultCurrency,
                        ExpirationDate = null,
                        IconSource = repair.RepairType != null
                            ? repair.RepairType.Category.GetIconCategory()
                            : "refill_icon.png"
                    });
                }
            }

            // --- 2. ЗАПРАВКИ ---
            if (vehicle.Refills != null)
            {
                foreach (var refill in vehicle.Refills)
                {
                    string refillSubtitle = !string.IsNullOrWhiteSpace(refill.FuelType)
                        ? $"{refill.VolumeLiters} {vehicle.UnitVolume} • {refill.FuelType}"
                        : $"{refill.VolumeLiters} {vehicle.UnitVolume}";

                    events.Add(new TimelineEvent
                    {
                        RecordId = refill.Id,
                        Type = EventType.Refill,
                        Date = refill.DateRefill,
                        Title = refill.Title,
                        Subtitle = refillSubtitle,
                        Mileage = $"{refill.Mileage:N0} {vehicle.UnitDistance}",
                        Cost = refill.Cost,
                        CurrencySign = !string.IsNullOrWhiteSpace(refill.CurrentCurrencySing)
                            ? refill.CurrentCurrencySing
                            : defaultCurrency,
                        ExpirationDate = null,
                        IconSource = "refill_icon.png"
                    });
                }
            }

            // --- 3. ПРОЧИЕ РАСХОДЫ (ОСАГО, НАЛОГИ, ШТРАФЫ И Т.Д.) ---
            if (vehicle.RegularExpenses != null)
            {
                foreach (var expense in vehicle.RegularExpenses)
                {
                    events.Add(new TimelineEvent
                    {
                        RecordId = expense.Id,
                        Type = EventType.Expense,
                        ExpenseCategory = expense.Category,
                        Date = expense.DateExpense,
                        Title = expense.Title,
                        Subtitle = expense.Category.GetExpenseCategoryName(),
                        Mileage = null,
                        Cost = expense.Cost,
                        CurrencySign = !string.IsNullOrWhiteSpace(expense.CurrentCurrencySing)
                            ? expense.CurrentCurrencySing
                            : defaultCurrency,
                        ExpirationDate = expense.ExpirationDate,
                        IconSource = "expense_icon.png"
                    });
                }
            }

            _journalDB = events;
            SearchJournal();
        }

        #endregion

        #region Навигация и действия с карточками

        /// <summary>
        /// Открывает меню выбора типа новой записи (Заправка / Ремонт / Прочий расход).
        /// </summary>
        [RelayCommand]
        public async Task ShowMenuAdd()
        {
            if (SelectedVehicle == null) return;

            var result = await _dialogService.ShowDisplayAddMenu();
            if (string.IsNullOrWhiteSpace(result)) return;

            var parameters = new Dictionary<string, object>
            {
                { "VehicleId", SelectedVehicle.Id }
            };

            switch (result)
            {
                case "⛽ Заправку":
                    await _navigationService.GoNavigation("CreateRefillView", parameters);
                    break;

                case "🛠 Ремонт":
                    await _navigationService.GoNavigation("CreateRepairView", parameters);
                    break;

                case "🧾 Прочий расход":
                    await _navigationService.GoNavigation("CreateExpenseView", parameters);
                    break;
            }
        }

        [RelayCommand]
        private void SelectVehicle(Vehicle? vehicle)
        {
            if (vehicle != null)
                SelectedVehicle = vehicle;
        }

        /// <summary>
        /// Кебаб-меню карточки события: редактирование или удаление.
        /// </summary>
        [RelayCommand]
        public async Task ShowEventOptions(TimelineEvent selectedTimeLine)
        {
            if (selectedTimeLine == null) return;

            var action = await _dialogService.ShowDisplayAction();
            if (action == "Отмена" || string.IsNullOrWhiteSpace(action)) return;

            if (action == "Редактировать")

            {
                switch (selectedTimeLine.Type)
                {
                    case EventType.Repair:
                        await _navigationService.GoNavigation("CreateRepairView", new Dictionary<string, object>
                        {
                            { "RepairId", selectedTimeLine.RecordId }
                        });
                        break;

                    case EventType.Refill:
                        await _navigationService.GoNavigation("CreateRefillView", new Dictionary<string, object>                  
                        {
                            { "RefillId", selectedTimeLine.RecordId }
                        });
                        break;

                    case EventType.Expense:
                        await _navigationService.GoNavigation("CreateExpenseView", new Dictionary<string, object>
                        {
                            { "ExpenseId", selectedTimeLine.RecordId }
                        });
                        break;
                }
            }
            else if (action == "Удалить")
            {
                Result deleteResult = selectedTimeLine.Type switch
                {
                    EventType.Repair => await _dataService.DeleteRepairAsync(selectedTimeLine.RecordId, _cts.Token),
                    EventType.Refill => await _dataService.DeleteRefillAsync(selectedTimeLine.RecordId, _cts.Token),
                    EventType.Expense => await _dataService.DeleteRegularExpenseAsync(selectedTimeLine.RecordId, _cts.Token),
                    _ => Result.ErrorCreate("Неизвестный тип события")
                };

                if (deleteResult.Success)
                {
                    // Удаляем из обоих списков, чтобы запись не вернулась при следующем поиске
                    _journalDB.Remove(selectedTimeLine);
                    JournalEvents.Remove(selectedTimeLine);
                }
            }
        }

        /// <summary>
        /// Открывает подробную карточку события при нажатии на элемент списка.
        /// </summary>
        [RelayCommand]
        public async Task EventTapped(TimelineEvent selectedTimeLine)
        {
            if (selectedTimeLine == null) return;

            switch (selectedTimeLine.Type)
            {
                case EventType.Repair:
                    await _navigationService.GoNavigation("CardRepairView", new Dictionary<string, object>
                    {
                        { "RepairId", selectedTimeLine.RecordId }
                    });
                    break;

                case EventType.Refill:
                    await _navigationService.GoNavigation("CardRefillView", new Dictionary<string, object>
                    {
                        { "RefillId", selectedTimeLine.RecordId }
                    });
                    break;

                case EventType.Expense:
                    //await _navigationService.GoNavigation("CardExpenseView", new Dictionary<string, object>
                    //{
                    //    { "ExpenseId", selectedTimeLine.RecordId }
                    //});
                    break;
            }
        }

        /// <summary>
        /// Отменяет активные асинхронные операции при закрытии страницы.
        /// </summary>
        [RelayCommand]
        public void CancelToken()
        {
            _cts.Cancel();
            _cts.Dispose();
            _cts = new CancellationTokenSource();

            _searchCts?.Cancel();
            _searchCts?.Dispose();
            _searchCts = null;
        }

        #endregion

        #region Поиск и фильтрация

        /// <summary>
        /// Один раз заполняет списки типов событий и категорий (защита от дублирования при OnAppearing).
        /// </summary>
        public void SetSearchJournal()
        {
            if (EventTypes.Any()) return;

            foreach (EventType eventType in Enum.GetValues<EventType>())
            {
                EventTypes.Add(eventType.GetTypeName());
            }

            foreach (RepairCategory category in Enum.GetValues<RepairCategory>())
            {
                _repairCategories.Add(category.GetDisplay());
            }

            // Для расходов добавляем пункт сброса фильтра в начало списка
            _expenseCategories.Add(AllExpenseCategoriesText);
            foreach (ExpenseCategory category in Enum.GetValues<ExpenseCategory>())
            {
                _expenseCategories.Add(category.GetExpenseCategoryName());
            }
        }

        /// <summary>
        /// Переключает элементы в Picker категорий без пересоздания коллекции.
        /// </summary>
        private void SetCurrentCategories(List<string> source)
        {
            SelectedCategory = null;
            CurrentCategories.Clear();
            foreach (var item in source)
            {
                CurrentCategories.Add(item);
            }
        }

        /// <summary>
        /// Фильтрует события по тексту, типу и категории в фоновом потоке и безопасно обновляет UI.
        /// </summary>
        public void SearchJournal()
        {
            // Отменяем предыдущий поиск, если пользователь быстро меняет фильтры
            _searchCts?.Cancel();
            _searchCts?.Dispose();
            _searchCts = new CancellationTokenSource();
            var token = _searchCts.Token;

            // Делаем снимок списка, чтобы фоновый поток не конфликтовал с удалением/обновлением
            var snapshot = _journalDB.ToList();
            string query = SearchText;
            string eventTypeFilter = SelectedEventType;
            string categoryFilter = SelectedCategory;
            bool isCategoryActive = IsCategoryFilterVisible;

            Task.Run(() =>
            {
                try
                {
                    if (token.IsCancellationRequested) return;

                    IEnumerable<TimelineEvent> filtered = snapshot;

                    // 1. Поиск по тексту
                    if (!string.IsNullOrWhiteSpace(query))
                    {
                        filtered = filtered.Where(c =>
                            (c.Title != null && c.Title.Contains(query, StringComparison.OrdinalIgnoreCase)) ||
                            (c.Subtitle != null && c.Subtitle.Contains(query, StringComparison.OrdinalIgnoreCase)));
                    }

                    // 2. Фильтр по типу события (сравнение напрямую через GetTypeName(), без GetEventType())
                    if (!string.IsNullOrWhiteSpace(eventTypeFilter) && eventTypeFilter != EventType.AllEvent.GetTypeName())
                    {
                        var matchedType = Enum.GetValues<EventType>()
                            .Cast<EventType?>()
                            .FirstOrDefault(t => t!.Value.GetTypeName() == eventTypeFilter);

                        if (matchedType.HasValue)
                        {
                            filtered = filtered.Where(c => c.Type == matchedType.Value);
                        }
                    }

                    // 3. Фильтр по категории (Ремонт / Доп. расходы)
                    if (isCategoryActive && !string.IsNullOrWhiteSpace(categoryFilter))
                    {
                        if (eventTypeFilter == EventType.Repair.GetTypeName() &&
                            categoryFilter != RepairCategory.AllCategory.GetDisplay())
                        {
                            var matchedRepairCat = Enum.GetValues<RepairCategory>()
                                .Cast<RepairCategory?>()
                                .FirstOrDefault(r => r!.Value.GetDisplay() == categoryFilter);

                            if (matchedRepairCat.HasValue)
                            {
                                filtered = filtered.Where(c => c.RepairCategory == matchedRepairCat.Value);
                            }
                        }
                        else if (eventTypeFilter == EventType.Expense.GetTypeName() &&
                                 categoryFilter != AllExpenseCategoriesText)
                        {
                            var matchedExpenseCat = Enum.GetValues<ExpenseCategory>()
                                .Cast<ExpenseCategory?>()
                                .FirstOrDefault(e => e!.Value.GetExpenseCategoryName() == categoryFilter);

                            if (matchedExpenseCat.HasValue)
                            {
                                filtered = filtered.Where(c => c.ExpenseCategory == matchedExpenseCat.Value);
                            }
                        }
                    }

                    var finalList = filtered.OrderByDescending(e => e.Date).ToList();
                    if (token.IsCancellationRequested) return;

                    _mainThreadService.RunUIThread(() =>
                    {
                        if (token.IsCancellationRequested) return;

                        JournalEvents.Clear();
                        foreach (var item in finalList)
                        {
                            JournalEvents.Add(item);
                        }
                    });
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine($"[SEARCH ERROR] {ex}");
                }
            }, token);
        }

        #endregion
    }
}
using AutoCareDiray.Shared.Interface;
using AutoCareDiray.Shared.Models.RepairModel;
using AutoCareDiray.Shared.Models.Validation;
using AutoCareDiray.Shared.Models.VehicleModel;
using AutoCareDiray.Shared.Service.Data;
using AutoCareDiray.Shared.Service.ResultService;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.IO;
using Microsoft.EntityFrameworkCore.Diagnostics;


namespace AutoCareDiray.Shared.ViewModels.VehicleViewModel
{
    public partial class CreateVehicleViewModel : BaseViewModel
    {
        #region Основные поля для работы

        private readonly VehicleValidation _vehicleValidation;
        private readonly IPhotoPicker _photoPicker;
        private readonly IUnitService _unitService;
        private CancellationTokenSource _cts;
        private Vehicle _vehicle;
        private string defaultPhoto = "add_photo_image.png";
        //Инициализирована ли страница
        private bool _isInitilized = false;
        //переключатель с создания авто на обновление данных авто
        private bool _isUpdateVehicle = false;
        #endregion


        #region Свойства для работы UI

        public ObservableCollection<string> UnitDistances { get; set; } = new();
        public ObservableCollection<string> UnitVolumes { get; set; } = new();

        [ObservableProperty]
        private bool isYearPurchaseError = false;
        [ObservableProperty]
        private bool isMileageError = false;
        [ObservableProperty]
        private bool isTypeVehicleError = false;
        [ObservableProperty]
        private bool isNameVehicleError = false;
        [ObservableProperty]
        private bool isFuelTankError = false;


        [ObservableProperty]
        private string nameVehicle = String.Empty;
        [ObservableProperty]
        private string vinCode = String.Empty;
        [ObservableProperty]
        private string stateNumber = String.Empty;
        [ObservableProperty]
        private string selectedTypeVehicle = String.Empty;
        [ObservableProperty]
        private string transmissionType = String.Empty;
        [ObservableProperty]
        private string pathPhoto = "add_photo_image.png";
        [ObservableProperty]
        private string buttonName = "Создать";
        [ObservableProperty]
        private string statusMessage;
        [ObservableProperty]
        private string selectedUnitDistance;
        [ObservableProperty]
        private string selectedUnitVolume;
        [ObservableProperty]
        public string fuelTankText;
        [ObservableProperty]
        public string mileageText;


        [ObservableProperty]
        private double mileage;
        [ObservableProperty]
        private double fuelTank;


        [ObservableProperty]
        private DateTime dateNow = DateTime.Today;
        [ObservableProperty]
        private DateTime yearPurchaseSelected = new DateTime(1970, 1, 1);

        private bool _newPhoto;


       
        #endregion


        public CreateVehicleViewModel(IDialogService dialogService,IDataService dataService,INavigationService navigation,IPhotoPicker photoPicker,
            VehicleValidation vehicleValidation,IUnitService units) : base(dialogService,dataService,navigation)
        {
            _vehicleValidation = vehicleValidation;
            _photoPicker = photoPicker;
            _unitService = units;
            _vehicleValidation.ErrorsChanged += (s, e) => OnErrorsChangedUI(e);
            _cts = new CancellationTokenSource();
        }


        #region Получение текса ошибок

        public bool HasErrors => _vehicleValidation.HasErrors;
        public string MileageError => _vehicleValidation.GetErrors(nameof(MileageError)) as string ?? String.Empty;
        public string YearPurchaseError => _vehicleValidation.GetErrors(nameof(YearPurchaseError)) as string ?? String.Empty;
        public string TypeVehicleError => _vehicleValidation.GetErrors(nameof(TypeVehicleError)) as string ?? String.Empty;
        public string NameVehicleError => _vehicleValidation.GetErrors(nameof(NameVehicleError)) as string ?? String.Empty;
        public string FuelTankError => _vehicleValidation.GetErrors(nameof(FuelTankError)) as string ?? String.Empty;

        #endregion


        /// <summary>
        /// Инициализация при обновлении данных авто
        /// </summary>
        /// <param name="VehicleId"></param>
        /// <returns></returns>
        [RelayCommand]
        public async Task InitilizeUpdateVeicle(int VehicleId)
        {
            if (_isInitilized) return;
            if (VehicleId < 0) return;

            var result = await _dataService.GetVehicleAsync(VehicleId, _cts.Token);
            if (result.Success)
            {
                var resultVehicle = result as Result<Vehicle>;
                _vehicle = resultVehicle.Data ?? new Vehicle();

                _isUpdateVehicle = true;
                ButtonName = "Изменить";

                if (File.Exists(_vehicle.PhotoVehicle)) PathPhoto = _vehicle.PhotoVehicle;
                NameVehicle = _vehicle.NameVehicle;
                YearPurchaseSelected = _vehicle.YearPurchase;
                Mileage = _vehicle.Mileage;
                StateNumber = _vehicle.StateNumber;
                SelectedTypeVehicle = _vehicle.VehicleType;
                VinCode = _vehicle.VinCode;
                FuelTank = _vehicle.FuelTank;
                if (string.IsNullOrWhiteSpace(_vehicle.TransmissionType) == false) TransmissionType = _vehicle.TransmissionType;
                _isInitilized = true;
                InitilizeUnits();
            }
        }

        /// <summary>
        /// Инициализация при создании авто
        /// </summary>
        [RelayCommand]
        public void InitilizeForCreateVeicle()
        {
            if (_isInitilized) return;
            InitilizeUnits();
        }

        private void InitilizeUnits()
        {
            var unitsDistance = _unitService.GetListUnitDistances();
            var unitsVolume = _unitService.GetListUnitVolume();

            UnitDistances.Clear();
            UnitVolumes.Clear();

            foreach (var unit in unitsDistance) UnitDistances.Add(unit);
            foreach (var unit in unitsVolume) UnitVolumes.Add(unit);

            if (_isUpdateVehicle)
            {
                SelectedUnitDistance = UnitDistances.Where(x => x == _vehicle.UnitDistance).FirstOrDefault() ?? UnitDistances.First();
                SelectedUnitVolume = UnitVolumes.Where(x => x == _vehicle.UnitVolume).FirstOrDefault() ?? UnitVolumes.First();
            }
            else
            {
                SelectedUnitDistance = UnitDistances.First();
                SelectedUnitVolume = UnitVolumes.First();
            }

            MileageText = $"Введите пробег в  ({SelectedUnitDistance})";
            FuelTankText = $"Введите объем топливного бака в ({SelectedUnitVolume})";
        }

        /// <summary>
        /// Создание авто
        /// </summary>
        /// <returns></returns>
        [RelayCommand]
        public async Task ProcessingAsync()
        {
            ValidationAll();
            if (HasErrors)
            {
                await _dialogService.ShowToastAsync("Ошибка. Проверте все поля");
                return;
            }


            var vehicle = new Vehicle
                (NameVehicle,
                YearPurchaseSelected, VinCode,
                StateNumber.ToUpper(), TransmissionType,
                SelectedTypeVehicle, Mileage,
                FuelTank, SelectedUnitDistance, SelectedUnitVolume);

            var resultPhoto = await SavePhoto();

            vehicle.PhotoVehicle = resultPhoto;

            if (_isUpdateVehicle)
            {
                vehicle.Id = _vehicle.Id;
                await EditVehicle(vehicle);
            } // переход на обновление данных авто
            else
            {
                var result = await _dataService.CreateVehicleAsync(vehicle, _cts.Token);

                if (result.Success)
                {
                    await _dialogService.ShowToastAsync("ТС создано");
                    await _navigationService.GoToBack();
                }
                else StatusMessage = result.ErrorMessage;
            }
        }

        /// <summary>
        /// Обновление данных авто
        /// </summary>
        /// <param name="vehicle"></param>
        /// <returns></returns>
        public async Task EditVehicle(Vehicle vehicle)
        {
            var result = await _dataService.UpdateVehicleAsync(vehicle, _cts.Token);
            if (result.Success)
            {
                await _dialogService.ShowToastAsync("Данные обновлены");
                await _navigationService.GoToBack();
            }
            else StatusMessage = result.ErrorMessage;
        }

        /// <summary>
        /// Добавление фото для авто
        /// </summary>
        [RelayCommand]
        public async Task PickPhoto()
        {
            var result = await _photoPicker.PickPhotoAsync();
            if (result.Success)
            {
                var photoLocation = result as Result<string>;
                PathPhoto = photoLocation.Data;
                _newPhoto = true;
            }
        }

        private async Task<string> SavePhoto()
        {
            if (_newPhoto)
            {
                var result = await _photoPicker.SavePhotoAsync(PathPhoto, _cts.Token);
                if (result.Success)
                {
                    if (_vehicle != null)
                    {
                        if (File.Exists(_vehicle.PhotoVehicle)) await _photoPicker.DeletePhoto(_vehicle.PhotoVehicle);
                    }
                    var resultPhoto = result as Result<string>;
                    return resultPhoto.Data;
                }
                else
                {

                    await _dialogService.ShowToastAsync(result.ErrorMessage);
                    return defaultPhoto;
                }
            }
            else
            {
                return PathPhoto;
            }
        } //save photo

        #region Методы CommunityToolKit

        partial void OnMileageChanged(double value)
        {
            IsMileageError = _vehicleValidation.ValidationMileage(value);
        }
        partial void OnYearPurchaseSelectedChanged(DateTime value)
        {
           IsYearPurchaseError = _vehicleValidation.ValidationDate(YearPurchaseSelected);
        }
        partial void OnSelectedTypeVehicleChanged(string value)
        {
           IsTypeVehicleError = _vehicleValidation.ValidationTypeVehicle(value);
        }
        partial void OnNameVehicleChanged(string value)
        {
           IsNameVehicleError = _vehicleValidation.ValidationNameVehicle(value);
        }
        partial void OnFuelTankChanged(double value)
        {
            IsFuelTankError = _vehicleValidation.ValidationFuelTank(value);
        }
        partial void OnSelectedUnitDistanceChanged(string value)
        {
            MileageText = $"Введите пробег в  ({value})";
        }
        partial void OnSelectedUnitVolumeChanged(string value)
        {
            FuelTankText = $"Введите объем топливного бака в ({value})";
        }
        partial void OnSelectedUnitDistanceChanged(string? oldValue, string newValue)
        {
            if(Mileage == 0) return;
            Mileage = _unitService.GetConvertedMileage(Mileage, newValue,_vehicle.UnitDistance);
            _vehicle.UnitDistance = newValue;
        }
        partial void OnSelectedUnitVolumeChanged(string? oldValue, string newValue)
        {
            if (FuelTank == 0) return;
            FuelTank = _unitService.GetConvertedVolume(FuelTank, newValue, _vehicle.UnitVolume);
            _vehicle.UnitVolume = newValue;
        }


        #endregion

        private void ValidationAll()
        {
            IsMileageError = _vehicleValidation.ValidationMileage(Mileage);
            IsYearPurchaseError =  _vehicleValidation.ValidationDate(YearPurchaseSelected);
            IsTypeVehicleError = _vehicleValidation.ValidationTypeVehicle(SelectedTypeVehicle);
            IsNameVehicleError = _vehicleValidation.ValidationNameVehicle(NameVehicle);
            IsFuelTankError = _vehicleValidation.ValidationFuelTank(FuelTank);
        }

        /// <summary>
        /// Метод которые вызывает event 
        /// </summary>
        /// <param name="e"></param>
        private void OnErrorsChangedUI(DataErrorsChangedEventArgs e)
        {
            OnPropertyChanged(nameof(HasErrors));
            OnPropertyChanged(e.PropertyName);
        }
       
        /// <summary>
        /// Удаление токена
        /// </summary>
        public void CancelToken()
        {
            _cts.Cancel();
            _cts.Dispose();
            _cts = new CancellationTokenSource();
        }

        /// <summary>
        /// Отписка от эвента
        /// </summary>
        [RelayCommand]
        public void OffEvent()
        {
            _vehicleValidation.ErrorsChanged -= (s,e) => OnErrorsChangedUI(e);
        }

    }
}

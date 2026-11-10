using AutoCareDiray.Shared.Interface;
using AutoCareDiray.Shared.Models.Validation;
using AutoCareDiray.Shared.Models.VehicleModel;
using AutoCareDiray.Shared.Service.Data;
using AutoCareDiray.Shared.Service.ResultService;
using AutoCareDiray.Shared.ViewModels.VehicleViewModel;
using Moq;
using Xunit;

namespace AutoCareDiray.Tests.ViewModels
{
    public class CreateVehicleViewModelTests
    {
        private readonly Mock<IDialogService> _mockDialogService;
        private readonly Mock<IDataService> _mockDataService;
        private readonly Mock<INavigationService> _mockNavigationService;
        private readonly Mock<IPhotoPicker> _mockPhotoPicker;
        private readonly Mock<IUnitService> _mockUnitService;
        private readonly VehicleValidation _vehicleValidation;

        public CreateVehicleViewModelTests()
        {
            _mockDialogService = new Mock<IDialogService>();
            _mockDataService = new Mock<IDataService>();
            _mockNavigationService = new Mock<INavigationService>();
            _mockPhotoPicker = new Mock<IPhotoPicker>();
            _mockUnitService = new Mock<IUnitService>();
            _vehicleValidation = new VehicleValidation(); // Реальный объект валидации

            // Настраиваем моки для единиц измерения, чтобы InitilizeUnits не падал
            _mockUnitService.Setup(s => s.GetListUnitDistances()).Returns(new List<string> { "км", "мили" });
            _mockUnitService.Setup(s => s.GetListUnitVolume()).Returns(new List<string> { "л", "галлоны" });
            _mockUnitService.Setup(s => s.GetConvertedMileage(It.IsAny<double>(), It.IsAny<string>(), It.IsAny<string>())).Returns(0);
            _mockUnitService.Setup(s => s.GetConvertedVolume(It.IsAny<double>(), It.IsAny<string>(), It.IsAny<string>())).Returns(0);
        }

        [Fact]
        public async Task ProcessingAsync_ShouldCreateVehicle_WhenDataIsValidAndNoPhoto()
        {
            // 1. Arrange (Подготовка)
            var viewModel = new CreateVehicleViewModel(
                _mockDialogService.Object,
                _mockDataService.Object,
                _mockNavigationService.Object,
                _mockPhotoPicker.Object,
                _vehicleValidation,
                _mockUnitService.Object
            );

            // Инициализируем данные (эмулируем ввод пользователя)
            viewModel.InitilizeForCreateVeicle();

            viewModel.NameVehicle = "Toyota Camry";
            viewModel.VinCode = "XWB3K32EDLA123456";
            viewModel.StateNumber = "A123BC777";
            viewModel.SelectedTypeVehicle = "Седан";
            viewModel.TransmissionType = "Автомат";
            viewModel.Mileage = 10000;
            viewModel.FuelTank = 60;
            viewModel.YearPurchaseSelected = new DateTime(2020, 1, 1);
            // Единицы измерения берутся из InitilizeUnits, но убедимся, что они выбраны
            viewModel.SelectedUnitDistance = "км";
            viewModel.SelectedUnitVolume = "л";

            // Эмулируем успешное сохранение в DataService
            _mockDataService
                .Setup(s => s.CreateVehicleAsync(It.IsAny<Vehicle>(), It.IsAny<System.Threading.CancellationToken>()))
                .ReturnsAsync(new Result { Success = true });

            // 2. Act (Действие)
            await viewModel.ProcessingAsync();

            // 3. Assert (Проверка)
            // Проверяем, что метод создания был вызван ровно 1 раз
            _mockDataService.Verify(s => s.CreateVehicleAsync(It.IsAny<Vehicle>(), It.IsAny<System.Threading.CancellationToken>()), Times.Once);

            // Проверяем, что была попытка навигации назад (значит, успех прошел)
            _mockNavigationService.Verify(n => n.GoToBack(), Times.Once);

            // Проверяем, что тост об успехе был показан
            _mockDialogService.Verify(d => d.ShowToastAsync("ТС создано"), Times.Once);
        }

        [Fact]
        public async Task ProcessingAsync_ShouldShowError_WhenValidationFails()
        {
            // 1. Arrange
            var viewModel = new CreateVehicleViewModel(
                _mockDialogService.Object,
                _mockDataService.Object,
                _mockNavigationService.Object,
                _mockPhotoPicker.Object,
                _vehicleValidation,
                _mockUnitService.Object
            );

            viewModel.InitilizeForCreateVeicle();

            // Оставляем имя пустым, чтобы сработала валидация
            viewModel.NameVehicle = "";
            viewModel.SelectedTypeVehicle = "Седан";
            viewModel.Mileage = 100;
            viewModel.FuelTank = 50;
            viewModel.SelectedUnitDistance = "км";
            viewModel.SelectedUnitVolume = "л";

            // 2. Act
            await viewModel.ProcessingAsync();

            // 3. Assert
            // DataService НЕ должен быть вызван
            _mockDataService.Verify(s => s.CreateVehicleAsync(It.IsAny<Vehicle>(), It.IsAny<System.Threading.CancellationToken>()), Times.Never);

            // Должен быть показан тост об ошибке
            _mockDialogService.Verify(d => d.ShowToastAsync("Ошибка. Проверте все поля"), Times.Once);
        }
    }
}
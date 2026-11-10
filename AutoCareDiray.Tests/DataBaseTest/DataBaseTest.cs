using AutoCareDiray.Shared.Data;
using AutoCareDiray.Shared.Models.RepairModel;
using AutoCareDiray.Shared.Models.VehicleModel;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace AutoCareDiray.Tests.Database
{
    public class DatabaseTests
    {
        private AppDBContex CreateInMemoryContext()
        {
            // Создаем соединение с SQLite в памяти
            var connection = new SqliteConnection("DataSource=:memory:");
            connection.Open(); // Важно! Без этого база сразу закроется

            var options = new DbContextOptionsBuilder<AppDBContex>()
                .UseSqlite(connection)
                .Options;

            var context = new AppDBContex(options);

            // Создаем таблицы
            context.Database.EnsureCreated();

            return context;
        }

        [Fact]
        public async Task CanCreateVehicle_WithAllFields()
        {
            // Arrange
            using var context = CreateInMemoryContext();

            var vehicle = new Vehicle
            {
                NameVehicle = "Toyota Camry",
                VinCode = "XWB3K32EDLA123456",
                StateNumber = "A123BC777",
                TransmissionType = "Автомат",
                VehicleType = "Седан",
                Mileage = 50000,
                FuelTank = 60,
                UnitDistance = "км",
                UnitVolume = "л",
                YearPurchase = new DateTime(2020, 1, 1)
            };

            // Act
            context.Vehicles.Add(vehicle);
            await context.SaveChangesAsync();

            // Assert
            var savedVehicle = await context.Vehicles.FirstOrDefaultAsync();
            Assert.NotNull(savedVehicle);
            Assert.Equal("Toyota Camry", savedVehicle.NameVehicle);
            Assert.Equal("л", savedVehicle.UnitVolume); // Проверяем, что поле сохранилось!
        }

        [Fact]
        public async Task CascadeDelete_RemovesRelatedData()
        {
            // Arrange
            using var context = CreateInMemoryContext();

            var vehicle = new Vehicle
            {
                NameVehicle = "Test Car",
                VehicleType = "Седан",
                UnitDistance = "км",
                UnitVolume = "л",
                FuelTank = 50,
                Mileage = 1000
            };

            context.Vehicles.Add(vehicle);
            await context.SaveChangesAsync();

            // Добавляем ремонт
            var repair = new Repair
            {
                VehicleId = vehicle.Id,
                Description = "Замена масла",
                DateRepair = DateTime.Now
            };
            context.Repairs.Add(repair);
            await context.SaveChangesAsync();

            // Act - удаляем машину
            context.Vehicles.Remove(vehicle);
            await context.SaveChangesAsync();

            // Assert - ремонт тоже должен удалиться
            var repairs = await context.Repairs.ToListAsync();
            Assert.Empty(repairs);
        }

        [Fact]
        public async Task Vehicle_WithUnitVolume_CanBeSaved()
        {
            // Этот тест проверяет именно вашу ошибку с UnitVolume
            using var context = CreateInMemoryContext();

            var vehicle = new Vehicle
            {
                NameVehicle = "Test",
                VehicleType = "Седан",
                UnitDistance = "км",
                UnitVolume = "л", // Вот это поле было проблемой!
                FuelTank = 50,
                Mileage = 1000
            };

            // Act & Assert - не должно быть исключений
            context.Vehicles.Add(vehicle);
            await context.SaveChangesAsync();

            var saved = await context.Vehicles.FirstAsync();
            Assert.Equal("л", saved.UnitVolume);
        }
    }
}
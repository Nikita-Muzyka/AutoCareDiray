using AutoCareDiray.Shared.Models.ExpenseModel;
using AutoCareDiray.Shared.Models.Notes;
using AutoCareDiray.Shared.Models.RefillModel;
using AutoCareDiray.Shared.Models.RepairModel;
using AutoCareDiray.Shared.Models.VehicleModel;
using Microsoft.EntityFrameworkCore;
using System;

namespace AutoCareDiray.Shared.Data
{
    public class AppDBContex : DbContext
    {
        public AppDBContex(DbContextOptions<AppDBContex> options) : base(options)
        {
        }

        // Пустой конструктор (для миграций)
        public AppDBContex()
        {
        }
        public DbSet<Vehicle> Vehicles { get; set; }
        public DbSet<Repair> Repairs { get; set; }
        public DbSet<RepairType> RepairTypes { get; set; }
        public DbSet<VehicleNotes> VehicleNotes { get; set; }
        public DbSet<Refill> Refills { get; set; }
        public DbSet<RegularExpense> RegularExpenses { get; set; }

        protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
        {
            // Этот метод используется ТОЛЬКО для миграций (когда EF Tools запускают проект)
            if (!optionsBuilder.IsConfigured)
            {
                var dbPath = Path.Combine(Environment.GetFolderPath(
                    Environment.SpecialFolder.LocalApplicationData), "ACDApp.db");

                optionsBuilder.UseSqlite($"Data Source={dbPath}");
            }

        }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            // Каскадное удаление для заправок
            modelBuilder.Entity<Vehicle>()
                        .HasMany(v => v.Refills)
                        .WithOne(r => r.Vehicle)
                        .HasForeignKey(r => r.VehicleId)
                        .OnDelete(DeleteBehavior.Cascade);

            // Каскадное удаление для ремонтов
            modelBuilder.Entity<Vehicle>()
                        .HasMany(v => v.Repairs)
                        .WithOne(r => r.Vehicle)
                        .HasForeignKey(r => r.VehicleId)
                        .OnDelete(DeleteBehavior.Cascade);

            // ✅ Правильная настройка, когда нет свойства Vehicle в VehicleNotes
            modelBuilder.Entity<Vehicle>()
                        .HasMany(v => v.Notes)
                        .WithOne() // ← Без параметра!
                        .HasForeignKey(n => n.VehicleId)
                        .OnDelete(DeleteBehavior.Cascade);

            // ✅ ДОБАВЬТЕ ЭТО: Каскадное удаление для типов ремонтов
            modelBuilder.Entity<Vehicle>()
                        .HasMany(v => v.RepairTypes)
                        .WithOne(rt => rt.Vehicle)
                        .HasForeignKey(rt => rt.VehicleId)
                        .OnDelete(DeleteBehavior.Cascade);

            // Запчасти в ремонтах
            modelBuilder.Entity<Repair>()
                        .HasMany(r => r.SpareParts)
                        .WithOne()
                        .OnDelete(DeleteBehavior.Cascade);

        }
    }
}

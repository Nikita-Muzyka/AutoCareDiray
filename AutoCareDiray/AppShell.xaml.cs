
using AutoCareDiray.View;
using AutoCareDiray.View.VehicleView;
using AutoCareDiray.View.RepairView;
using AutoCareDiray.View.RefillView;
using AutoCareDiray.View.ExpenseView;
using AutoCareDiray.Shared.Models.ExpenseModel;

namespace AutoCareDiray
{
    public partial class AppShell : Shell
    {
        public AppShell()
        {
            InitializeComponent();
            Routing.RegisterRoute("CreateRefillView", typeof(CreateRefillView));
            Routing.RegisterRoute("CreateVehicleView", typeof(CreateVehicleView));
            Routing.RegisterRoute("CardVehicleView", typeof(CardVehicleView));
            Routing.RegisterRoute("CreateRepairView", typeof(CreateRepairView));
            Routing.RegisterRoute("CardRepairView", typeof(CardRepairView));
            Routing.RegisterRoute("CardRefillView", typeof(CardRefillView));
            Routing.RegisterRoute("CreateExpenseView", typeof(CreateExpenseView));
        }
    }
}

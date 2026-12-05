using AutoCareDiray.Shared.ViewModels.ExpenseViewModel;

namespace AutoCareDiray.View.ExpenseView;

public partial class CreateExpenseView : ContentPage, IQueryAttributable
{
    private readonly CreateExpenseViewModel _viewModel;

    public CreateExpenseView(CreateExpenseViewModel vm)
    {
        InitializeComponent();
        _viewModel = vm;
        BindingContext = _viewModel;
    }

    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        if (query != null)
        {
            _viewModel.InitializeCommand.Execute(query);
        }
    }
}
using AutoCareDiray.Shared.ViewModels.GraphsViewModel;

namespace AutoCareDiray.View.GraphsView;

public partial class GraphsView : ContentPage
{
    private readonly GraphsViewModel _viewModel;

    public GraphsView(GraphsViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        BindingContext = _viewModel;
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        // Запускаем асинхронную загрузку списка машин при открытии страницы
        _viewModel.InitializeCommand.Execute(null);
    }
}
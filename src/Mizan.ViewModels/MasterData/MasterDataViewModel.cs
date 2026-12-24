using Mizan.ViewModels.Infrastructure;

namespace Mizan.ViewModels.MasterData;

/// <summary>The "Master data" screen (administrators only): one tab per kind of data.</summary>
public sealed class MasterDataViewModel : ObservableObject
{
    MasterTabViewModel selectedTab;

    public MasterDataViewModel(AppSession session)
    {
        Tabs = new MasterTabViewModel[]
        {
            new CustomersTabViewModel(session),
            new MaterialsTabViewModel(session),
            new VehiclesTabViewModel(session),
            new LocationsTabViewModel(session),
            new UsersTabViewModel(session),
            new FeesTabViewModel(session),
            new CompanyTabViewModel(session)
        };
        selectedTab = Tabs[0];
    }

    public IReadOnlyList<MasterTabViewModel> Tabs { get; }

    public MasterTabViewModel SelectedTab
    {
        get => selectedTab;
        set { if (SetProperty(ref selectedTab, value)) value.Load(); }
    }

    /// <summary>Called when the screen is shown.</summary>
    public void Load() => selectedTab.Load();
}

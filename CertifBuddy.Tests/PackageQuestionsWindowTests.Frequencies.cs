using System.Windows;
using System.Windows.Controls;
using CertifBuddy.Core;
using CertifBuddy.Desktop;

namespace CertifBuddy.Tests;

public sealed partial class PackageQuestionsWindowTests
{
    private void VerifyPackageFrequencies_ValidatesSavesCancelsAndRebalancesSelection()
    {
        MainWindow? main = null;
        try
        {
            var first = CreatePackageData(2);
            var second = CreatePackageData(1);
            Store.CreatePackage(first.Package, first.Cards, first.Package.CreatedAt);
            Store.CreatePackage(second.Package, second.Cards, second.Package.CreatedAt);
            Store.SaveSettings(Store.GetSettings() with
            {
                ActivePackageId = first.Package.Id,
                ReviewPackageIds = null,
                ReviewPackagePercentages = null,
                AssistantEnabled = false
            });
            main = new MainWindow(new AssistantSession(), Store, () => false);
            main.Show();
            Control<Button>(main, "NavigationPackagesButton").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            var frequencyButton = Control<Button>(main, "PackageFrequenciesButton");
            Assert.AreEqual(Visibility.Collapsed, frequencyButton.Visibility);
            var packages = Control<ListBox>(main, "PackagesList");
            main.UpdateLayout();
            var secondIndex = packages.Items.Cast<object>().Select((item, index) => (item, index))
                .Single(pair => GetPackageId(pair.item) == second.Package.Id).index;
            RowControl<Button>(packages, secondIndex, "SetActivePackageButton")
                .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            main.UpdateLayout();
            Assert.AreEqual(Visibility.Visible, frequencyButton.Visibility);

            RunModal(main,
                () => frequencyButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)),
                editor =>
                {
                    var window = Assert.IsInstanceOfType<PackageFrequencyWindow>(editor);
                    var rows = Control<ItemsControl>(window, "FrequencyRows").Items
                        .Cast<PackageFrequencyWindow.FrequencyRow>().ToArray();
                    CollectionAssert.AreEqual(new[] { "50", "50" }, rows.Select(row => row.Percentage).ToArray());
                    window.Close();
                });
            Assert.IsNull(Store.GetSettings().ReviewPackagePercentages);

            RunModal(main,
                () => frequencyButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)),
                editor =>
                {
                    var window = Assert.IsInstanceOfType<PackageFrequencyWindow>(editor);
                    var fields = VisualDescendants(window).OfType<TextBox>().ToArray();
                    var firstField = fields.Single(field =>
                        Assert.IsInstanceOfType<PackageFrequencyWindow.FrequencyRow>(field.DataContext).Id == first.Package.Id);
                    var secondField = fields.Single(field => !ReferenceEquals(field, firstField));
                    var save = Control<Button>(window, "SaveFrequenciesButton");
                    foreach (var invalid in new[] { "", "0", "-1", "101", "1.5", "text" })
                    {
                        firstField.Text = invalid;
                        save.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                        Assert.IsTrue(window.IsVisible);
                        Assert.AreEqual(Visibility.Visible,
                            Control<TextBlock>(window, "ValidationMessage").Visibility);
                        Assert.IsNull(Store.GetSettings().ReviewPackagePercentages);
                    }

                    firstField.Text = "70";
                    Assert.AreEqual("30", secondField.Text);
                    var sliders = VisualDescendants(window).OfType<Slider>().ToArray();
                    var firstSlider = sliders.Single(slider =>
                        Assert.IsInstanceOfType<PackageFrequencyWindow.FrequencyRow>(slider.DataContext).Id == first.Package.Id);
                    var secondSlider = sliders.Single(slider => !ReferenceEquals(slider, firstSlider));
                    Assert.AreEqual(70.0, firstSlider.Value);
                    secondSlider.Value = 40;
                    Assert.AreEqual("60", firstField.Text);
                    Assert.AreEqual("40", secondField.Text);
                    firstSlider.Value = 80;
                    Assert.AreEqual("20", secondField.Text);
                    Assert.AreEqual(20.0, secondSlider.Value);
                    firstField.Text = "99";
                    Assert.AreEqual("1", secondField.Text);
                    save.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                });
            var saved = Store.GetSettings().ReviewPackagePercentages!;
            Assert.AreEqual(99, saved[first.Package.Id]);
            Assert.AreEqual(1, saved[second.Package.Id]);
            RunModal(main,
                () => frequencyButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)),
                editor =>
                {
                    var rows = Control<ItemsControl>(editor, "FrequencyRows").Items
                        .Cast<PackageFrequencyWindow.FrequencyRow>().ToArray();
                    Assert.AreEqual("99", rows.Single(row => row.Id == first.Package.Id).Percentage);
                    rows.Single(row => row.Id == first.Package.Id).Percentage = "50";
                    editor.Close();
                });
            Assert.AreEqual(99, Store.GetSettings().ReviewPackagePercentages![first.Package.Id]);

            main.UpdateLayout();
            var tags = Control<ItemsControl>(main, "SelectedReviewPackageTags");
            VisualDescendants(tags).OfType<Button>().First().RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert.AreEqual(Visibility.Collapsed, frequencyButton.Visibility);
            Assert.AreEqual(100, Store.GetSettings().ReviewPackagePercentages!.Values.Single());
            main.UpdateLayout();
            var deselectedId = new[] { first.Package.Id, second.Package.Id }
                .Single(id => !Store.GetSettings().ReviewPackagePercentages!.ContainsKey(id));
            var deselectedIndex = packages.Items.Cast<object>().Select((item, index) => (item, index))
                .Single(pair => GetPackageId(pair.item) == deselectedId).index;
            RowControl<Button>(packages, deselectedIndex, "SetActivePackageButton")
                .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert.AreEqual(Visibility.Visible, frequencyButton.Visibility);
            Assert.HasCount(2, Store.GetSettings().ReviewPackagePercentages!);
            CollectionAssert.AreEqual(new[] { 50, 50 },
                Store.GetSettings().ReviewPackagePercentages!.Values.ToArray());
            VerifyFrequencySliderRedistribution(main);
        }
        finally
        {
            main?.Close();
        }
    }

    private void VerifyFrequencySliderRedistribution(Window owner)
    {
        var now = DateTimeOffset.UtcNow;
        var packages = Enumerable.Range(0, 3)
            .Select(index => new PackageRecord($"slider-{index}", $"Package {index}", now, now)).ToArray();
        var editor = new PackageFrequencyWindow(packages, null) { Owner = owner };
        RunModal(owner, () => editor.ShowDialog(), window =>
        {
            var sliders = VisualDescendants(window).OfType<Slider>().ToArray();
            var fields = VisualDescendants(window).OfType<TextBox>().ToArray();
            CollectionAssert.AreEqual(new[] { 34.0, 33.0, 33.0 }, sliders.Select(slider => slider.Value).ToArray());
            sliders[2].Value = 50;
            CollectionAssert.AreEqual(new[] { "17", "33", "50" }, fields.Select(field => field.Text).ToArray());
            sliders[0].Value = 30;
            CollectionAssert.AreEqual(new[] { "30", "20", "50" }, fields.Select(field => field.Text).ToArray());
            sliders[2].Value = 98;
            CollectionAssert.AreEqual(new[] { "1", "1", "98" }, fields.Select(field => field.Text).ToArray());
            sliders[0].Value = 98;
            CollectionAssert.AreEqual(new[] { "98", "1", "1" }, fields.Select(field => field.Text).ToArray());
            fields[0].Text = "1";
            CollectionAssert.AreEqual(new[] { 1.0, 98.0, 1.0 }, sliders.Select(slider => slider.Value).ToArray());
            fields[2].Text = "99";
            Control<Button>(window, "SaveFrequenciesButton").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert.IsTrue(window.IsVisible, "99% would leave less than 1% for each other package.");
            fields[2].Text = "25";
            CollectionAssert.AreEqual(new[] { "1", "74", "25" }, fields.Select(field => field.Text).ToArray());
            Control<Button>(window, "SaveFrequenciesButton").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        });
        CollectionAssert.AreEqual(new[] { 1, 74, 25 }, packages.Select(package => editor.Percentages![package.Id]).ToArray());

        var hundredPackages = Enumerable.Range(0, 100)
            .Select(index => new PackageRecord($"limit-{index}", $"Package {index}", now, now)).ToArray();
        var limitEditor = new PackageFrequencyWindow(hundredPackages, null) { Owner = owner };
        RunModal(owner, () => limitEditor.ShowDialog(), window =>
        {
            var rows = Control<ItemsControl>(window, "FrequencyRows").Items
                .Cast<PackageFrequencyWindow.FrequencyRow>().ToArray();
            Assert.IsTrue(rows.All(row => row.Maximum == 1 && row.Value == 1));
            rows[0].Value = 50;
            Assert.IsTrue(rows.All(row => row.Value == 1));
            window.Close();
        });
        Assert.IsNull(limitEditor.Percentages);
    }

    private static string GetPackageId(object item)
    {
        var name = new TextBlock { DataContext = item };
        name.SetBinding(TextBlock.TextProperty, new System.Windows.Data.Binding("Summary.Package.Id"));
        return name.Text;
    }
}

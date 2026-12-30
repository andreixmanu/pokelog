using System.Text.RegularExpressions;
using System.Xml.Linq;
using Xunit;

namespace PokeLog.Tests;

public sealed class AndroidNavigationArchitectureTests
{
    private static string RepoRoot => FindRepoRoot();

    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "PokeLog.sln")))
            dir = dir.Parent;
        return dir?.FullName ?? throw new InvalidOperationException("Could not locate PokeLog.sln");
    }

    [Fact]
    public void AllAndroidXamlFiles_AreWellFormedXml()
    {
        string androidDir = Path.Combine(RepoRoot, "PokeLog.Android");
        var xamlFiles = Directory.GetFiles(androidDir, "*.xaml", SearchOption.AllDirectories)
            .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}")
                     && !f.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}"))
            .ToList();

        Assert.NotEmpty(xamlFiles);
        foreach (string file in xamlFiles)
        {
            var ex = Record.Exception(() => XDocument.Load(file));
            Assert.True(ex is null, $"Invalid XML in {file}: {ex?.Message}");
        }
    }

    [Fact]
    public void BottomTabBar_LivesOnceInMainHostPage_NotInsideTabPages()
    {
        string viewsDir = Path.Combine(RepoRoot, "PokeLog.Android", "Views");
        string hostPath = Path.Combine(viewsDir, "MainHostPage.xaml");

        Assert.True(File.Exists(hostPath), "MainHostPage.xaml must exist to keep a single persistent tab bar and prevent switch shake.");
        string hostXaml = File.ReadAllText(hostPath);
        Assert.Single(Regex.Matches(hostXaml, @"<controls:FloatingTabBar\b"));

        string[] tabPages =
        [
            "ProfilePage.xaml",
            "LivingDexPage.xaml",
            "BoxViewerPage.xaml",
            "OverviewPage.xaml",
            "PokedexPage.xaml",
            "MilestonesPage.xaml",
        ];

        foreach (string page in tabPages)
        {
            string xaml = File.ReadAllText(Path.Combine(viewsDir, page));
            Assert.DoesNotContain("controls:FloatingTabBar", xaml);
            Assert.DoesNotContain("Margin=\"-", xaml);
        }
    }

    [Fact]
    public void BoxViewerPage_HasSafeColorBindings_AndNoBorderWrappingCollectionView()
    {
        string xamlPath = Path.Combine(RepoRoot, "PokeLog.Android", "Views", "BoxViewerPage.xaml");
        var doc = XDocument.Load(xamlPath);

        foreach (var attr in doc.Descendants().Attributes("BackgroundColor"))
        {
            if (attr.Value.StartsWith("{Binding", StringComparison.Ordinal))
            {
                Assert.Contains("Converter=", attr.Value);
            }
        }

        foreach (var cv in doc.Descendants().Where(e => e.Name.LocalName == "CollectionView"))
        {
            Assert.NotEqual("Border", cv.Parent?.Name.LocalName);
        }
    }

    [Fact]
    public void FloatingTabBar_UsesDirectCallback_NotShellGoToAsync()
    {
        string csPath = Path.Combine(RepoRoot, "PokeLog.Android", "Controls", "FloatingTabBar.xaml.cs");
        string source = File.ReadAllText(csPath);

        Assert.DoesNotContain("GoToAsync", source);
        Assert.DoesNotContain("Shell.Current", source);
    }

    [Fact]
    public void MountedTabPages_DoNotDereferenceDetachedContentProperty()
    {
        string viewsDir = Path.Combine(RepoRoot, "PokeLog.Android", "Views");
        string[] tabPages =
        [
            "ProfilePage.xaml.cs",
            "LivingDexPage.xaml.cs",
            "BoxViewerPage.xaml.cs",
            "OverviewPage.xaml.cs",
            "PokedexPage.xaml.cs",
            "MilestonesPage.xaml.cs",
        ];

        foreach (string page in tabPages)
        {
            string source = File.ReadAllText(Path.Combine(viewsDir, page));
            Assert.DoesNotContain("Content.Width", source);
            Assert.DoesNotContain("Content.Height", source);
            Assert.DoesNotContain("Content.SizeChanged", source);
        }

        string hostSource = File.ReadAllText(Path.Combine(viewsDir, "MainHostPage.xaml.cs"));
        Assert.Contains("BindingContext = mainViewModel", hostSource);

        string secondScreenXaml = File.ReadAllText(Path.Combine(viewsDir, "SecondScreenPage.xaml"));
        Assert.DoesNotContain("Path=BindingContext.OpenSourceGameCommand", secondScreenXaml);
        Assert.Contains("Path=Context.Main.LivingDex.OpenSourceGameCommand", secondScreenXaml);
    }

    [Fact]
    public void Android_And_Wpf_StructuralInvariants_PreventRegressions()
    {
        string androidDir = Path.Combine(RepoRoot, "PokeLog.Android");
        string mauiProgram = File.ReadAllText(Path.Combine(androidDir, "MauiProgram.cs"));
        foreach (string page in new[] { "ProfilePage", "LivingDexPage", "BoxViewerPage", "OverviewPage", "PokedexPage", "MilestonesPage", "OptionsPage", "MainHostPage", "AppShell" })
        {
            Assert.Contains($"AddTransient<{page}>()", mauiProgram);
            Assert.DoesNotContain($"AddSingleton<{page}>()", mauiProgram);
        }

        string overviewXaml = File.ReadAllText(Path.Combine(androidDir, "Views", "OverviewPage.xaml"));
        int overviewNextUpStart = overviewXaml.IndexOf("NextClosestMilestones", StringComparison.Ordinal);
        Assert.True(overviewNextUpStart >= 0);
        string overviewNextUp = overviewXaml.Substring(overviewNextUpStart);

        string secondScreenXaml = File.ReadAllText(Path.Combine(androidDir, "Views", "SecondScreenPage.xaml"));
        int nextUpStart = secondScreenXaml.IndexOf("NextClosestMilestones", StringComparison.Ordinal);
        int nextUpEnd = secondScreenXaml.IndexOf("LIVING DEX COMPANION VIEW", nextUpStart, StringComparison.Ordinal);
        Assert.True(nextUpStart >= 0 && nextUpEnd > nextUpStart);
        string secondScreenNextUp = secondScreenXaml.Substring(nextUpStart, nextUpEnd - nextUpStart);

        foreach (string xaml in new[] { overviewNextUp, secondScreenNextUp })
        {
            Assert.DoesNotContain("{Binding CategoryName}", xaml);
            Assert.DoesNotContain("{Binding DisplayProgress}", xaml);
            Assert.Contains("{Binding Subtitle}", xaml);
            Assert.Contains("{Binding StatusPillText}", xaml);
        }
        Assert.Contains("IsVisible=\"{Binding HasError}\"", overviewXaml);
        Assert.Contains("IsVisible=\"{Binding HasStatusMessage}\"", overviewXaml);

        string androidBoxXaml = File.ReadAllText(Path.Combine(androidDir, "Views", "BoxViewerPage.xaml"));
        Assert.Contains("ItemSizingStrategy=\"MeasureAllItems\"", androidBoxXaml);

        string convertersCs = File.ReadAllText(Path.Combine(androidDir, "Converters", "MauiValueConverters.cs"));
        Assert.Contains("catch (OperationCanceledException)", convertersCs);

        string secondaryHostCs = File.ReadAllText(Path.Combine(androidDir, "Platforms", "Android", "AndroidSecondaryDisplayHost.cs"));
        Assert.Contains("DetachPage()", secondaryHostCs);
        Assert.Contains("OnDisplayRemoved()", secondaryHostCs);

        // WPF invariants
        string wpfDir = Path.Combine(RepoRoot, "PokeLog");
        string mainWindowCs = File.ReadAllText(Path.Combine(wpfDir, "Views", "MainWindow.xaml.cs"));
        Assert.Contains("OnClosed(EventArgs e)", mainWindowCs);
        Assert.Contains("ViewModel.Dispose()", mainWindowCs);

        string mainWindowXaml = File.ReadAllText(Path.Combine(wpfDir, "Views", "MainWindow.xaml"));
        Assert.Contains("IsHitTestVisible=\"False\"", mainWindowXaml);

        string wpfBoxXaml = File.ReadAllText(Path.Combine(wpfDir, "Views", "BoxViewerPage.xaml"));
        Assert.Contains("VirtualizingStackPanel.IsVirtualizing=\"True\"", wpfBoxXaml);
    }
}

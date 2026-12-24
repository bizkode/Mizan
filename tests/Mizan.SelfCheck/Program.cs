using Mizan.SelfCheck;

// dotnet run --project tests/Mizan.SelfCheck -c Release              run every check
// dotnet run --project tests/Mizan.SelfCheck -c Release -- render <folder>   write sample receipts/reports as PDF
//
// The repository root is found from the program's own location; set AWB_ROOT to override it.
string root = Environment.GetEnvironmentVariable("AWB_ROOT")
              ?? Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", ".."));
string assets = Path.Combine(root, "src", "Mizan.App", "Assets");

if (args.Length >= 2 && args[0] == "render")
{
    RenderSamples.Run(args[1], assets);
    Console.WriteLine("rendered to " + args[1]);
    return 0;
}

Console.WriteLine("Mizan self-check");
LocalizationChecks.Run(root);
ScaleChecks.Run();
RuleChecks.Run(assets);
DatabaseChecks.Run(assets);
LicenseChecks.Run();
KeyToolChecks.Run(root);
ViewModelChecks.Run(assets);
FeatureChecks.Run(assets);
FeeAndActivityChecks.Run(assets);
PerformanceChecks.Run(assets);
DocumentChecks.Run(assets);
return Check.Finish();

using Xunit;

// Each test class spins up its own WebApplicationFactory<Program>, which re-invokes
// Program.Main via reflection to capture a fresh host. Program.cs has process-wide
// static state (the bootstrap Serilog Log.Logger, EnvLoader's Environment.SetEnvironmentVariable
// calls) that isn't safe for concurrent Main() invocations — running test classes in parallel
// intermittently races and fails host capture with a misleading
// "entry point exited without ever building an IHost" error. Keep this assembly's test
// classes sequential; it's a small integration suite, so the cost is negligible.
[assembly: CollectionBehavior(DisableTestParallelization = true)]

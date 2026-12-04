using OledSaver.Tests;

// Accept and ignore --windows for historical invocation compatibility.
_ = args.Any(arg => string.Equals(arg, "--windows", StringComparison.OrdinalIgnoreCase));

return TestRunner.Run(CoreTests.All());

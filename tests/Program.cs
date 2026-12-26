using EriMixer;

int passed = 0;
void Check(bool ok, string name) { if (!ok) throw new Exception(name); Console.WriteLine("PASS " + name); passed++; }
var policy = new FakePolicy();
var router = new AppOutputRouting(policy);
router.SetOutput(new uint[] { 10, 10, 20, 0 }, "speaker", new[] { "speaker" });
Check(policy.Writes.Count == 6, "Distinct application PIDs and three roles only; PID zero excluded");
Check(policy.Writes.All(x => x.Pid is 10 or 20), "Other applications untouched");
Check(router.GetOutput(new uint[] { 10, 20 }) == new OutputSelection(true, "speaker"), "Read back common preference");
router.SetOutput(new uint[] { 10, 20 }, null, Array.Empty<string>());
Check(router.GetOutput(new uint[] { 10, 20 }) == new OutputSelection(true, null), "Default clears app preference");
int writes = policy.Writes.Count;
try { router.SetOutput(new uint[] { 10 }, "unplugged", new[] { "speaker" }); throw new Exception("Expected rejection"); } catch (InvalidOperationException) { }
Check(policy.Writes.Count == writes, "Disconnected device rejected before mutation");
try { router.SetOutput(new uint[] { 0 }, null, Array.Empty<string>()); throw new Exception("Expected rejection"); } catch (InvalidOperationException) { }
Check(policy.Writes.Count == writes, "System Sounds cannot alter system routing");
policy.Values[(20, 2)] = "different";
Check(!router.GetOutput(new uint[] { 10, 20 }).IsUniform, "Mixed roles/PIDs do not show a false checkmark");
policy.Values[(20, 2)] = null;
policy.FailOnceAt = (20, 1);
try { router.SetOutput(new uint[] { 10, 20 }, "speaker", new[] { "speaker" }); throw new Exception("Expected failure"); } catch (InvalidOperationException) { }
Check(router.GetOutput(new uint[] { 10, 20 }) == new OutputSelection(true, null), "Partial write failure rolls back changed roles");
Check(AppOutputRouting.PackEndpoint("device") == @"\\?\SWD#MMDEVAPI#device#{e6327cad-dcec-4949-ae8a-991e976a79d2}", "Render endpoint packing");
Check(AppOutputRouting.UnpackEndpoint(AppOutputRouting.PackEndpoint("device")) == "device", "Endpoint round trip");
Check(AppOutputRouting.UnpackEndpoint(null) == null, "Null is Default (System)");
writes = policy.Writes.Count;
try { router.GetOutput(Array.Empty<uint>()); throw new Exception("Expected empty target rejection"); } catch (InvalidOperationException) { }
Check(policy.Writes.Count == writes, "Closed application query never mutates preferences");
policy.ThrowOnRead = true;
try { router.SetOutput(new uint[] { 10 }, "speaker", new[] { "speaker" }); throw new Exception("Expected read failure"); } catch (InvalidOperationException) { }
Check(policy.Writes.Count == writes, "Snapshot read failure makes no writes");
policy.ThrowOnRead = false;
policy.IgnoreNextSet = true;
try { router.SetOutput(new uint[] { 10 }, "speaker", new[] { "speaker" }); throw new Exception("Expected readback failure"); } catch (InvalidOperationException) { }
Check(router.GetOutput(new uint[] { 10 }) == new OutputSelection(true, null), "Unconfirmed write rejected and restored");
router.SetOutput(new uint[] { 10 }, "SPEAKER", new[] { "speaker" });
Check(router.GetOutput(new uint[] { 10 }) == new OutputSelection(true, "SPEAKER"), "Endpoint identity comparison ignores case");
policy.FailAlwaysAt = (20, 1);
try { router.SetOutput(new uint[] { 10, 20 }, "speaker", new[] { "speaker" }); throw new Exception("Expected rollback failure"); }
catch (AggregateException ex) { Check(ex.InnerExceptions.Count == 2, "Rollback failure is reported explicitly"); }
Check(AppDisplayName.FromIdentity(@"C:\Users\Example\Private\APP.EXE") == "APP.EXE", "Display fallback does not expose local executable path");
Check(AppDisplayName.FromIdentity("System Sounds") == "System Sounds", "System sounds label preserved");
Check(AppDisplayName.FromIdentity("Audio session 123") == "Audio session 123", "PID fallback label preserved");
Console.WriteLine($"{passed} routing tests passed");

sealed class FakePolicy : IAppAudioPolicy
{
 public Dictionary<(uint, int), string?> Values = new();
 public List<(uint Pid, int Role, string? Endpoint)> Writes = new();
 public (uint, int)? FailOnceAt;
 public (uint, int)? FailAlwaysAt;
 public bool ThrowOnRead, IgnoreNextSet;
 public string? Get(uint pid, int role) => ThrowOnRead ? throw new InvalidOperationException("Injected read failure") : Values.GetValueOrDefault((pid, role));
 public void Set(uint pid, int role, string? endpoint)
 {
  if (FailOnceAt == (pid, role)) { FailOnceAt = null; throw new InvalidOperationException("Injected policy failure"); }
  if (FailAlwaysAt == (pid, role)) throw new InvalidOperationException("Injected persistent failure");
  if (IgnoreNextSet) { IgnoreNextSet = false; return; }
  Writes.Add((pid, role, endpoint)); Values[(pid, role)] = endpoint;
 }
}

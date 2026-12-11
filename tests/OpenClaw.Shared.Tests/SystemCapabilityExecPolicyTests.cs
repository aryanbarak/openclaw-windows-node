using System;
using System.IO;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using OpenClaw.Shared;
using OpenClaw.Shared.Capabilities;
using OpenClaw.Shared.ExecApprovals;
using Xunit;

namespace OpenClaw.Shared.Tests;

public class SystemCapabilityExecPolicyTests
{
    private static JsonElement Parse(string json) => JsonDocument.Parse(json).RootElement;

    private static string CreateTempDir()
    {
        var dir = Path.Combine(Path.GetTempPath(), "oc-exec-policy-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        return dir;
    }

    private sealed class AlwaysCannotPresent : ICanPresentEvaluator
    {
        public bool CanPresent(string? sessionKey = null) => false;
    }

    private sealed class StubRunner : ICommandRunner
    {
        public string Name => "stub";
        public int RunCount { get; private set; }
        public Task<CommandResult> RunAsync(CommandRequest request, CancellationToken ct = default)
        {
            RunCount++;
            return Task.FromResult(new CommandResult
            {
                Stdout = "ok",
                Stderr = "",
                ExitCode = 0,
                TimedOut = false,
                DurationMs = 1,
            });
        }
    }

    [Fact]
    public async Task RunPrepare_SerializesDefaultExecPolicy()
    {
        var tempDir = CreateTempDir();
        try
        {
            using var store = new ExecApprovalsStore(tempDir, NullLogger.Instance);
            var cap = new SystemCapability(NullLogger.Instance);
            cap.SetApprovalsStore(store);

            var res = await cap.ExecuteAsync(new NodeInvokeRequest
            {
                Id = "prep-default",
                Command = "system.run.prepare",
                Args = Parse("""{"command":["git","--version"],"agentId":"main"}"""),
            });

            Assert.True(res.Ok);
            var payload = JsonSerializer.SerializeToElement(res.Payload);
            var execPolicy = payload.GetProperty("execPolicy");
            Assert.Equal("allowlist", execPolicy.GetProperty("security").GetString());
            Assert.Equal("on-miss", execPolicy.GetProperty("ask").GetString());
        }
        finally
        {
            Directory.Delete(tempDir, true);
        }
    }

    [Fact]
    public async Task ExecApprovalsGet_SerializesResolvedDefaultsWithoutBaseHash()
    {
        var tempDir = CreateTempDir();
        try
        {
            File.WriteAllText(
                Path.Combine(tempDir, "exec-approvals.json"),
                """
                {
                  "version": 1,
                  "defaults": {
                    "security": "allowlist",
                    "ask": "always",
                    "askFallback": "deny",
                    "autoAllowSkills": false
                  },
                  "agents": {}
                }
                """);

            using var store = new ExecApprovalsStore(tempDir, NullLogger.Instance);
            var cap = new SystemCapability(NullLogger.Instance);
            cap.SetApprovalsStore(store);

            var res = await cap.ExecuteAsync(new NodeInvokeRequest
            {
                Id = "get-resolved",
                Command = "system.execApprovals.get",
                Args = Parse("""{}"""),
            });

            Assert.True(res.Ok);
            var payload = JsonSerializer.SerializeToElement(res.Payload);
            Assert.False(payload.TryGetProperty("baseHash", out _));
            var resolvedDefaults = payload.GetProperty("resolvedDefaults");
            Assert.Equal("allowlist", resolvedDefaults.GetProperty("security").GetString());
            Assert.Equal("always", resolvedDefaults.GetProperty("ask").GetString());
            Assert.Equal("deny", resolvedDefaults.GetProperty("askFallback").GetString());
            Assert.False(resolvedDefaults.GetProperty("autoAllowSkills").GetBoolean());
        }
        finally
        {
            Directory.Delete(tempDir, true);
        }
    }

    [Fact]
    public async Task RunPrepare_ResolvesAgentSpecificAndWildcardPolicies()
    {
        var tempDir = CreateTempDir();
        try
        {
            File.WriteAllText(
                Path.Combine(tempDir, "exec-approvals.json"),
                """
                {
                  "version": 1,
                  "defaults": {
                    "security": "allowlist",
                    "ask": "on-miss",
                    "askFallback": "deny",
                    "autoAllowSkills": false
                  },
                  "agents": {
                    "*": {
                      "security": "allowlist",
                      "ask": "always"
                    },
                    "restricted": {
                      "security": "deny",
                      "ask": "deny"
                    },
                    "main": {
                      "security": "allowlist",
                      "ask": "off"
                    }
                  }
                }
                """);

            using var store = new ExecApprovalsStore(tempDir, NullLogger.Instance);
            var cap = new SystemCapability(NullLogger.Instance);
            cap.SetApprovalsStore(store);

            var mainRes = await cap.ExecuteAsync(new NodeInvokeRequest
            {
                Id = "prep-main",
                Command = "system.run.prepare",
                Args = Parse("""{"command":["git","status"],"agentId":"main"}"""),
            });
            Assert.True(mainRes.Ok);
            var mainPolicy = JsonSerializer.SerializeToElement(mainRes.Payload).GetProperty("execPolicy");
            Assert.Equal("allowlist", mainPolicy.GetProperty("security").GetString());
            Assert.Equal("off", mainPolicy.GetProperty("ask").GetString());

            var restrictedRes = await cap.ExecuteAsync(new NodeInvokeRequest
            {
                Id = "prep-restricted",
                Command = "system.run.prepare",
                Args = Parse("""{"command":["git","status"],"agentId":"restricted"}"""),
            });
            Assert.True(restrictedRes.Ok);
            var restrictedPolicy = JsonSerializer.SerializeToElement(restrictedRes.Payload).GetProperty("execPolicy");
            Assert.Equal("deny", restrictedPolicy.GetProperty("security").GetString());
            // Node-local ExecAsk.Deny maps fail-closed to strictest Gateway ExecAsk ("always").
            Assert.Equal("always", restrictedPolicy.GetProperty("ask").GetString());

            var otherRes = await cap.ExecuteAsync(new NodeInvokeRequest
            {
                Id = "prep-other",
                Command = "system.run.prepare",
                Args = Parse("""{"command":["git","status"],"agentId":"other-agent"}"""),
            });
            Assert.True(otherRes.Ok);
            var otherPolicy = JsonSerializer.SerializeToElement(otherRes.Payload).GetProperty("execPolicy");
            Assert.Equal("allowlist", otherPolicy.GetProperty("security").GetString());
            Assert.Equal("always", otherPolicy.GetProperty("ask").GetString());
        }
        finally
        {
            Directory.Delete(tempDir, true);
        }
    }

    [Fact]
    public async Task RunPrepare_FailsClosed_WhenApprovalsStoreMissingOrInvalid()
    {
        // 1. Missing store
        var noStoreCap = new SystemCapability(NullLogger.Instance);
        var missingRes = await noStoreCap.ExecuteAsync(new NodeInvokeRequest
        {
            Id = "prep-no-store",
            Command = "system.run.prepare",
            Args = Parse("""{"command":["git","--version"],"agentId":"main"}"""),
        });
        Assert.False(missingRes.Ok);
        Assert.Contains("approvals store", missingRes.Error ?? "", StringComparison.OrdinalIgnoreCase);

        // 2. Corrupt / malformed approvals file
        var tempDir = CreateTempDir();
        try
        {
            File.WriteAllText(Path.Combine(tempDir, "exec-approvals.json"), "{ invalid json !!!");
            using var store = new ExecApprovalsStore(tempDir, NullLogger.Instance);
            var cap = new SystemCapability(NullLogger.Instance);
            cap.SetApprovalsStore(store);

            var corruptRes = await cap.ExecuteAsync(new NodeInvokeRequest
            {
                Id = "prep-corrupt",
                Command = "system.run.prepare",
                Args = Parse("""{"command":["git","--version"],"agentId":"main"}"""),
            });
            Assert.False(corruptRes.Ok);
            Assert.Contains("Failed to resolve exec approvals policy", corruptRes.Error ?? "");
        }
        finally
        {
            Directory.Delete(tempDir, true);
        }
    }

    [Fact]
    public async Task PolicyTighteningBetweenPrepareAndExecution_StillEnforcesLivePolicyAndAllowlist()
    {
        var tempDir = CreateTempDir();
        try
        {
            var fakeBin = Path.Combine(tempDir, "tool.exe");
            File.WriteAllBytes(fakeBin, []);
            var approvalsPath = Path.Combine(tempDir, "exec-approvals.json");
            File.WriteAllText(
                approvalsPath,
                JsonSerializer.Serialize(new
                {
                    version = 1,
                    defaults = new { security = "allowlist", ask = "on-miss", askFallback = "deny", autoAllowSkills = false },
                    agents = new
                    {
                        main = new
                        {
                            allowlist = new[] { new { id = Guid.NewGuid(), pattern = fakeBin } },
                        },
                    },
                }));

            using var store = new ExecApprovalsStore(tempDir, NullLogger.Instance);
            var runner = new StubRunner();
            var coordinator = new ExecApprovalsCoordinator(
                store,
                new AlwaysCannotPresent(),
                new ExecApprovalV2NullPromptHandler(),
                NullLogger.Instance);
            var cap = new SystemCapability(NullLogger.Instance);
            cap.SetCommandRunner(runner);
            cap.SetApprovalsStore(store);
            cap.SetV2Handler(coordinator);

            // 1. Prepare reports allowlist / on-miss
            var prep = await cap.ExecuteAsync(new NodeInvokeRequest
            {
                Id = "prep-live",
                Command = "system.run.prepare",
                Args = Parse(JsonSerializer.Serialize(new { command = new[] { fakeBin }, agentId = "main" })),
            });
            Assert.True(prep.Ok);
            Assert.Equal("allowlist", JsonSerializer.SerializeToElement(prep.Payload).GetProperty("execPolicy").GetProperty("security").GetString());

            // 2. Un-allowlisted command is still denied under allowlist + askFallback=deny
            var unallowlistedBin = Path.Combine(tempDir, "other.exe");
            File.WriteAllBytes(unallowlistedBin, []);
            var deniedUnallowlisted = await cap.ExecuteAsync(new NodeInvokeRequest
            {
                Id = "run-unallowlisted",
                Command = "system.run",
                Args = Parse(JsonSerializer.Serialize(new { command = new[] { unallowlistedBin }, agentId = "main" })),
            });
            Assert.False(deniedUnallowlisted.Ok);
            Assert.Equal(0, runner.RunCount);

            // 3. Tighten policy to security=deny AFTER prepare, BEFORE execution
            File.WriteAllText(
                approvalsPath,
                """
                {
                  "version": 1,
                  "defaults": { "security": "deny", "ask": "always", "askFallback": "deny", "autoAllowSkills": false },
                  "agents": {}
                }
                """);

            // Execution must re-read live policy and deny even the previously allowlisted binary
            var runAfterTighten = await cap.ExecuteAsync(new NodeInvokeRequest
            {
                Id = "run-after-tighten",
                Command = "system.run",
                Args = Parse(JsonSerializer.Serialize(new { command = new[] { fakeBin }, agentId = "main" })),
            });
            Assert.False(runAfterTighten.Ok);
            Assert.Equal(0, runner.RunCount);
        }
        finally
        {
            Directory.Delete(tempDir, true);
        }
    }
}

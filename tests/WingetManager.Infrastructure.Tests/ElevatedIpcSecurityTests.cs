using System.IO.Pipes;
using System.Security.AccessControl;
using System.Security.Principal;
using FluentAssertions;
using WingetManager.Infrastructure.Elevation;

namespace WingetManager.Infrastructure.Tests;

public class ElevatedIpcSecurityTests
{
    [Theory]
    [InlineData("upgrade", "upgrade")]
    [InlineData("UPGRADE", "upgrade")]
    [InlineData("install", "install")]
    [InlineData("uninstall", "uninstall")]
    public void TryValidateCommand_AllowsAuthorizedVerbs(string input, string expected)
    {
        ElevatedIpcProtocol.TryValidateCommand(input, out var normalized).Should().BeTrue();
        normalized.Should().Be(expected);
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("exec")]
    [InlineData("powershell")]
    [InlineData("upgrade --override evil")]
    [InlineData("upgrade && calc")]
    public void TryValidateCommand_RejectsUnauthorizedVerbs(string input)
    {
        ElevatedIpcProtocol.TryValidateCommand(input, out _).Should().BeFalse();
    }

    [Theory]
    [InlineData("Microsoft.PowerToys")]
    [InlineData("7zip.7zip")]
    [InlineData("Python.Python.3.12")]
    [InlineData("Notepad++.Notepad++")]
    [InlineData("Git.Git")]
    public void TryValidatePackageId_AcceptsValidPackageIds(string id)
    {
        ElevatedIpcProtocol.TryValidatePackageId(id, out var normalized).Should().BeTrue();
        normalized.Should().Be(id);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("-flag")]
    [InlineData("--override")]
    [InlineData("Foo\" && calc.exe")]
    [InlineData("Foo;dir")]
    [InlineData("Foo|whoami")]
    [InlineData("Foo`whoami`")]
    [InlineData("Foo Bar")]
    [InlineData("..\\evil")]
    [InlineData("Foo/Bar")]
    [InlineData("Foo\nBar")]
    public void TryValidatePackageId_RejectsInjectionAndMalformedIds(string id)
    {
        ElevatedIpcProtocol.TryValidatePackageId(id, out _).Should().BeFalse();
    }

    [Fact]
    public void TryValidatePackageId_RejectsOverlongIdentifier()
    {
        string tooLong = new('a', 129);
        ElevatedIpcProtocol.TryValidatePackageId(tooLong, out _).Should().BeFalse();
    }

    [Fact]
    public void BuildWingetArguments_ConstructsTokenizedExactArguments()
    {
        var args = ElevatedIpcProtocol.BuildWingetArguments("upgrade", "Microsoft.PowerToys");
        args.Should().Equal(
            "upgrade",
            "--id", "Microsoft.PowerToys",
            "--exact",
            "--accept-source-agreements",
            "--accept-package-agreements",
            "--disable-interactivity");
    }

    [Fact]
    public void BuildWingetArguments_ThrowsOnInjectionPayload()
    {
        Action act = () => ElevatedIpcProtocol.BuildWingetArguments("upgrade", "Foo && calc.exe");
        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void CreateUserScopedPipeSecurity_AllowsCurrentUserAndDeniesNetworkAndAnonymous()
    {
        var security = ElevatedIpcProtocol.CreateUserScopedPipeSecurity();
        var rules = security.GetAccessRules(includeExplicit: true, includeInherited: false, typeof(SecurityIdentifier))
            .Cast<PipeAccessRule>()
            .ToList();

        using var identity = WindowsIdentity.GetCurrent();
        rules.Should().Contain(r =>
            r.IdentityReference == identity.User &&
            r.AccessControlType == AccessControlType.Allow);

        var networkSid = new SecurityIdentifier(WellKnownSidType.NetworkSid, null);
        var anonymousSid = new SecurityIdentifier(WellKnownSidType.AnonymousSid, null);
        var worldSid = new SecurityIdentifier(WellKnownSidType.WorldSid, null);

        rules.Should().Contain(r => r.IdentityReference == networkSid && r.AccessControlType == AccessControlType.Deny);
        rules.Should().Contain(r => r.IdentityReference == anonymousSid && r.AccessControlType == AccessControlType.Deny);
        rules.Should().NotContain(r => r.IdentityReference == worldSid && r.AccessControlType == AccessControlType.Allow);
    }

    [Fact]
    public async Task PipeIpcRoundTrip_ValidatesTokenAndPayloadBounds()
    {
        string pipeName = ElevatedIpcProtocol.GeneratePipeName();
        string token = ElevatedIpcProtocol.GenerateToken();

        ElevatedIpcProtocol.TryValidatePipeName(pipeName).Should().BeTrue();
        ElevatedIpcProtocol.TryValidateToken(token).Should().BeTrue();
        ElevatedIpcProtocol.FixedTimeTokenEquals(token, token).Should().BeTrue();
        ElevatedIpcProtocol.FixedTimeTokenEquals(token, ElevatedIpcProtocol.GenerateToken()).Should().BeFalse();

        var security = ElevatedIpcProtocol.CreateUserScopedPipeSecurity();
        await using var server = NamedPipeServerStreamAcl.Create(
            pipeName,
            PipeDirection.InOut,
            1,
            PipeTransmissionMode.Byte,
            PipeOptions.Asynchronous,
            ElevatedIpcProtocol.MaxMessageBytes,
            ElevatedIpcProtocol.MaxMessageBytes,
            security);

        var serverTask = Task.Run(async () =>
        {
            await server.WaitForConnectionAsync();
            var req = await ElevatedIpcProtocol.ReadMessageAsync<ElevatedIpcRequest>(server);
            req.Should().NotBeNull();
            ElevatedIpcProtocol.FixedTimeTokenEquals(req!.Token, token).Should().BeTrue();
            await ElevatedIpcProtocol.WriteMessageAsync(server, new ElevatedIpcResponse(true, 0, "OK"));
        });

        await using var client = new NamedPipeClientStream(".", pipeName, PipeDirection.InOut, PipeOptions.Asynchronous);
        await client.ConnectAsync(5000);
        await ElevatedIpcProtocol.WriteMessageAsync(client, new ElevatedIpcRequest("upgrade", "Git.Git", token));
        var resp = await ElevatedIpcProtocol.ReadMessageAsync<ElevatedIpcResponse>(client);

        await serverTask;
        resp.Should().NotBeNull();
        resp!.Success.Should().BeTrue();
        resp.ExitCode.Should().Be(0);
    }
}

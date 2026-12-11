using Application;
using Infrastructure;
using Npgsql;

namespace Api.Tests;

/// <summary>
/// A throw-away PostgreSQL database for one test class. It is created from the same schema.sql as the app
/// and dropped afterwards. It needs PostgreSQL running (docker compose up -d).
/// Set TEST_POSTGRES to use another server, for example "Host=localhost;Port=5432;Username=me;Password=secret".
/// </summary>
public sealed class TestDb : IDisposable
{
    private static readonly string Server =
        Environment.GetEnvironmentVariable("TEST_POSTGRES") ?? "Host=localhost;Port=15432;Username=fee;Password=fee";

    private readonly string _name = "feeledger_test_" + Guid.NewGuid().ToString("N")[..8];
    private int _counter;

    public NpgsqlDataSource Source { get; }
    public BranchService BranchSvc { get; }
    public ProgramService ProgramSvc { get; }
    public StudentService StudentSvc { get; }
    public PaymentService PaymentSvc { get; }

    public TestDb()
    {
        using (var admin = NpgsqlDataSource.Create(Server + ";Database=postgres"))
            Run(admin, $"CREATE DATABASE \"{_name}\"");

        Source = NpgsqlDataSource.Create($"{Server};Database={_name};Maximum Pool Size=100");
        Schema.ApplyAsync(Source).GetAwaiter().GetResult();

        BranchSvc = new BranchService(new BranchStore(Source));
        ProgramSvc = new ProgramService(new ProgramStore(Source), new NoCache());
        StudentSvc = new StudentService(new StudentStore(Source));
        PaymentSvc = new PaymentService(new PaymentStore(Source), TimeProvider.System);
    }

    private static void Run(NpgsqlDataSource source, string sql)
    {
        using var command = source.CreateCommand(sql);
        command.ExecuteNonQuery();
    }

    public void Dispose()
    {
        Source.Dispose();
        NpgsqlConnection.ClearAllPools();
        using var admin = NpgsqlDataSource.Create(Server + ";Database=postgres");
        Run(admin, $"DROP DATABASE IF EXISTS \"{_name}\" WITH (FORCE)");
    }

    public async Task<(long Id, int Code)> NewBranchAsync()
    {
        var n = Interlocked.Increment(ref _counter);
        var branch = await BranchSvc.CreateAsync(new CreateBranch($"Branch {n}", n));
        return (branch.Id, branch.Code);
    }

    /// <summary>A student admitted at the branch, in a new program with one course that costs <paramref name="fee"/>.</summary>
    public async Task<long> NewStudentAsync(long branchId, long fee, decimal discount = 0)
    {
        var n = Interlocked.Increment(ref _counter);
        var programId = await ProgramSvc.CreateAsync(new CreateProgram($"Program {n}", [new CreateCourse("Course", fee)]));
        var program = (await ProgramSvc.ListAsync()).Single(p => p.Id == programId);
        var admitted = await StudentSvc.AdmitAsync(
            new Admit(branchId, programId, "Test Student", "01712345678", [program.Courses[0].Id], discount));
        return admitted.Student.Id;
    }
}

internal sealed class NoCache : IProgramCache
{
    public Task<List<ProgramDto>> GetOrLoadAsync(Func<Task<List<ProgramDto>>> load) => load();
    public Task InvalidateAsync() => Task.CompletedTask;
}
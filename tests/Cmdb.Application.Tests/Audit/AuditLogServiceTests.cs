using Cmdb.Application.Audit;
using Cmdb.Application.Search;
using Cmdb.Domain.Audit;
using Cmdb.Domain.Identity;

namespace Cmdb.Application.Tests.Audit;

/// <summary>Only Administrators may see sign-ins and sign-outs, however they ask.</summary>
public class AuditLogServiceTests
{
    private static readonly AuditAction[] SignIns = [AuditAction.SignedIn, AuditAction.SignedOut];

    private readonly FakeCmdb _db = new();
    private readonly CapturingQuery _query = new();

    private AuditLogService Service => new(_query, _db, _db, _db);

    [Theory]
    [InlineData(Role.Reader)]
    [InlineData(Role.Editor)]
    public async Task Sign_ins_are_left_out_for_other_roles_even_when_asked_for(Role role)
    {
        _db.Role = role;

        await Service.GetLogAsync(new AuditLogQuery());
        Assert.Equal(SignIns, _query.Last!.ExcludedActions);
        await Service.GetLogAsync(new AuditLogQuery(Actions: SignIns));
        Assert.Equal(SignIns, _query.Last!.ExcludedActions);
    }

    [Fact]
    public async Task Administrators_see_everything()
    {
        _db.Role = Role.Administrator;

        await Service.GetLogAsync(new AuditLogQuery());

        Assert.Empty(_query.Last!.ExcludedActions);
    }

    private sealed class CapturingQuery : IAuditLogQuery
    {
        public AuditLogCriteria? Last { get; private set; }

        public Task<SearchPage<AuditEntryDto>> QueryAsync(AuditLogCriteria criteria, CancellationToken cancellationToken = default)
        {
            Last = criteria;
            return Task.FromResult(new SearchPage<AuditEntryDto>([], 0));
        }
    }
}

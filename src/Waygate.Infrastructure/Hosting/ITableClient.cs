namespace Waygate.Infrastructure.Hosting;

public interface ITableClient
{
    Task Update(TableUpdate update);

    Task Presence(IReadOnlyList<string> onlineMemberIds);

    Task Approval(bool isApproved);
}

using Waygate.ApiTests.Support;
using Waygate.Core.Campaigns;
using Waygate.Core.Catalog;
using Waygate.Core.Table;

namespace Waygate.ApiTests;

public sealed class AvatarTests
{
    private readonly TestTable table = new();

    public AvatarTests()
    {
        this.table.Dm(new PutDocument(new Picture { Id = "secret", Name = "The traitor" }));
        this.table.Dm(new PutDocument(new Picture { Id = "face", MemberId = TestTable.AnnaMember }));
        this.table.Dm(new ApproveMember(TestTable.AnnaMember, true));
    }

    [Fact]
    public void EveryoneSeesTheFaceAPlayerChose()
    {
        Assert.False(this.table.ViewOf(TestTable.BenMember).ContainsKey("face"));

        this.table.As(TestTable.AnnaMember, new ChooseAvatar("face"));

        Assert.Equal("face", ((Member)this.table.ViewOf(TestTable.BenMember)[TestTable.AnnaMember]).PictureId);
        Assert.True(this.table.ViewOf(TestTable.BenMember).ContainsKey("face"));
        this.table.As(TestTable.AnnaMember, new ChooseAvatar(null));
        Assert.False(this.table.ViewOf(TestTable.BenMember).ContainsKey("face"));
    }

    [Fact]
    public void AFaceNeverRevealsASecretPicture()
    {
        this.table.Refused(TestTable.AnnaMember, new ChooseAvatar("secret"));
        this.table.Refused(TestTable.BenMember, new ChooseAvatar("face"));
        this.table.Refused(TestTable.AnnaMember, new ChooseAvatar("nothing"));
    }

    [Fact]
    public void TheDungeonMasterHasAFaceToo()
    {
        this.table.Dm(new ChooseAvatar("secret"));

        Assert.Equal("secret", ((CampaignInfo)this.table.ViewOf(TestTable.AnnaMember)[CampaignInfo.FixedId]).DungeonMasterPictureId);
        Assert.Empty(((Picture)this.table.ViewOf(TestTable.AnnaMember)["secret"]).Name);
    }
}

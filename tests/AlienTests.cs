using SpaceHavenEditor.Core;

namespace SpaceHavenEditor.Tests;

public sealed class AlienTests : IDisposable
{
    private readonly Fixture _fixture = new();

    [Fact]
    public void A_save_without_aliens_has_no_reports() => Assert.Empty(Read("<monsters />"));

    [Fact]
    public void Parasites_are_described_by_what_they_are_doing()
    {
        var report = Assert.Single(Read("""
            <parasites>
              <p done="false" gx="40" gy="18" aliveTime="225" attachedTo="0" attachTime="0" sleepTime="0" />
              <p done="false" gx="38" gy="23" aliveTime="0" attachedTo="0" attachTime="0" sleepTime="1772" />
              <p done="false" gx="1" gy="1" aliveTime="9" attachedTo="44" attachTime="3" sleepTime="0" />
              <p done="true" gx="1" gy="1" aliveTime="1501" attachedTo="0" attachTime="0" sleepTime="0" />
            </parasites>
            """));

        Assert.Equal("TESTER", report.Ship);
        Assert.Equal("3 parasites", report.Summary);
        Assert.Contains("awake", report.Details[0]);
        Assert.Contains("about 1.2 days", report.Details[1]);
        Assert.Contains("face", report.Details[2]);
    }

    [Theory]
    [InlineData(1440, "about 1 day.")]
    [InlineData(5, "about 0.1 days.")]
    public void Time_until_a_parasite_wakes_reads_naturally(int sleep, string expected) =>
        Assert.Contains(expected, Assert.Single(Read($"<parasites><p done=\"false\" attachedTo=\"0\" sleepTime=\"{sleep}\" /></parasites>")).Details[0]);

    [Fact]
    public void Only_a_corpse_that_still_has_its_parasite_counts()
    {
        var report = Assert.Single(Read("""
            <items>
              <i id="1"><e cid="89" name="Jay" lname="Junior" dead="1"><cdata><parasite timer="0.0" incubateTime="0" /></cdata></e></i>
              <i id="2"><e cid="989" dead="1"><cdata><parasite timer="905.3" incubateTime="2578" /></cdata></e></i>
              <i id="3"><e cid="989" dead="1"><cdata /></e></i>
              <i id="4"><e cid="989" dead="1" /></i>
            </items>
            """));

        Assert.Equal("2 corpses with a parasite in them", report.Summary);
        Assert.Contains("Jay Junior", report.Details[0]);
        Assert.Contains("a Crawler", report.Details[1]);
    }

    [Fact]
    public void Living_aliens_cores_and_caves_are_counted_but_hallucinations_are_not()
    {
        var report = Assert.Single(Read("""
            <e x="3" y="3" m="107" />
            <mcaves><cave done="false" /><cave done="true" /></mcaves>
            <monsters>
              <m cid="989" /><m cid="989" /><m cid="989" dead="1" /><m cid="994" /><m cid="4298" />
            </monsters>
            """));

        Assert.Equal("1 evolving core, 1 alien cave, 1 Alien Egg, 2 Crawlers", report.Summary);
    }

    [Fact]
    public void Only_the_players_ships_are_reported()
    {
        const string crawler = "<monsters><m cid=\"989\" /></monsters>";
        var others = $"<ship sid=\"7\" sname=\"WRECK\">{crawler}<settings owner=\"Military\" /></ship><ship sid=\"8\" sname=\"BASE\" sta=\"1\">{crawler}<settings owner=\"Player\" /></ship>";
        var xml = With(crawler).Replace("</ships>", others + "</ships>");

        var aliens = SaveFile.Load(_fixture.Write(xml), Fixture.Library).Aliens;

        Assert.Equal(["TESTER", "BASE"], aliens.Select(a => a.Ship));
    }

    [Fact]
    public void Removing_parasites_takes_out_every_stage_and_nothing_else()
    {
        const string body = "<items><i id=\"2\"><e cid=\"989\" dead=\"1\"><cdata><parasite timer=\"905.3\" incubateTime=\"2578\" /></cdata></e></i></items>";
        const string loose = "<parasites><p done=\"false\" attachedTo=\"44\" sleepTime=\"0\" /><p done=\"false\" attachedTo=\"0\" sleepTime=\"1772\" /></parasites>";
        const string sick = "<c id=\"3118\" level=\"1\" /><c id=\"4079\" level=\"1\" />";
        const string mood = "<c id=\"83\" level=\"1\" />";
        const string stranger = "<ship sid=\"7\"><parasites><p done=\"false\" /></parasites><settings owner=\"Military\" /></ship>";
        var crafts = $"<crafts><c id=\"2\" cname=\"Brier\" side=\"Player\"><characters><c name=\"Flo\"><pers><conditions>{sick}</conditions></pers></c></characters></c></crafts>";
        string Build(string l, string b, string s, string c) => With(l + b).Replace(mood, mood + s).Replace("</ships>", stranger + "</ships>" + c);
        var before = Build(loose, body, sick, crafts).ReplaceLineEndings("\n");
        var after = Build("", body.Replace("<parasite timer=\"905.3\" incubateTime=\"2578\" />", ""), "", crafts.Replace(sick, "")).ReplaceLineEndings("\n");

        var save = SaveFile.Load(_fixture.Write(before), Fixture.Library);
        Assert.Equal((2, 1), (save.Parasites.Loose, save.Parasites.InBodies));
        Assert.Equal(["Ann Bell", "Flo"], save.Parasites.Infected);
        Assert.False(save.HasChanges);
        save.Parasites.IsOn = true;
        Assert.True(save.HasChanges);
        save.Save(_fixture.Backups);

        var written = SaveFile.Load(save.Path, Fixture.Library);
        Assert.False(written.Parasites.HasAny);
        Assert.Empty(written.Aliens);
        Assert.Equal(Normal(after), Normal(File.ReadAllText(save.Path)));

        static string Normal(string xml) => System.Xml.Linq.XDocument.Parse(System.Text.RegularExpressions.Regex.Replace(xml, @"<(\w+)></\1>", "<$1 />")).ToString();
    }

    private IReadOnlyList<AlienReport> Read(string content) => SaveFile.Load(_fixture.Write(With(content)), Fixture.Library).Aliens;

    private static string With(string content) => Fixture.Xml.Replace("<settings owner=\"Player\" />", content + "<settings owner=\"Player\" />");

    public void Dispose() => _fixture.Dispose();
}

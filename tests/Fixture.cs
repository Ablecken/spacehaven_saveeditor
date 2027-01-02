using System.Xml.Linq;
using SpaceHavenEditor.Core;

namespace SpaceHavenEditor.Tests;

/// <summary>A made-up library and save with the same structure as the real ones.</summary>
public sealed class Fixture : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("shedit").FullName;

    public Fixture() => Directory.CreateDirectory(Folder);

    public string Folder => Path.Combine(_root, "My game", "save");
    public string SafeRoot => Path.Combine(_root, "safe");
    public BackupStore Backups => new(Path.Combine(Folder, "game"), SafeRoot);

    public static GameLibrary Library { get; } = new(XElement.Parse("""
        <data>
          <Product>
            <product eid="1" type="Elementary" item="100"><name tid="1"/></product>
            <product eid="2" type="Process" item="0"><name tid="2"/></product>
            <product eid="158" type="Process" item="0"><name tid="158"/></product>
          </Product>
          <Item>
            <item mid="10"><name tid="10"/><fabricateable/><weapon weaponSkillLevel="3"/><backPackItem/></item>
            <item mid="11"><name tid="11"/><itemType type="Medicine"/></item>
            <item mid="13"><name/><duplicate refrenceItem="10" quality="Poor"/></item>
            <item mid="14"><name tid="14"/><fabricateable/><armor/></item>
            <item mid="12"><name tid="12"/><corpse/></item>
          </Item>
          <CharacterTrait>
            <trait id="70"><name tid="70"/><desc tid="71"/></trait>
            <trait id="72"><name tid="72"/></trait>
          </CharacterTrait>
          <CharacterCondition>
            <condition id="80"><name tid="80"/><recoverability/><moodAffects><l type="Health" change="0"/></moodAffects></condition>
            <condition id="81"><name tid="81"/><recoverability/><moodAffects><l type="Mood" change="5"/></moodAffects></condition>
            <condition id="82"><name tid="82"/><recoverability/><moodAffects><l type="Mood" change="-25"/></moodAffects></condition>
            <condition id="83"><name tid="83"/><recoverability><ifCon type="MoodLevel"/></recoverability><moodAffects><l type="Mood" change="-10"/></moodAffects></condition>
          </CharacterCondition>
          <Augmentation>
            <augment id="90"><name tid="90"/><rateAffects><l type="WorkSpeed" change="15"/></rateAffects></augment>
            <augment id="91"><name tid="91"/><subItems><l augment="92"/></subItems></augment>
            <augment id="92"><name tid="92"/><skillBoosts><l skill="Mining" levels="1"/></skillBoosts></augment>
          </Augmentation>
          <Monster>
            <monster cid="989"><monsterName tid="989"/><monsterType type="Monster1"/></monster>
            <monster cid="994"><monsterName/><monsterType type="Egg"/></monster>
            <monster cid="4298"><monsterName tid="8044"/><monsterType type="Hallucination"/></monster>
          </Monster>
          <Element>
            <me mid="107"><data><l type="Object"><element><preHive/></element></l></data></me>
            <me mid="50"><linked><l id="51"/></linked><objectInfo><name tid="50"/></objectInfo></me>
            <me mid="51"><data><stores capacity="250"/></data></me>
            <me mid="60"><objectInfo><name tid="60"/></objectInfo></me>
            <me mid="61"><data><stores capacity="8"/></data><objectInfo><name tid="61"/></objectInfo></me>
            <me mid="62"><data><stores capacity="5"/></data><objectInfo><name tid="62"/></objectInfo></me>
            <me mid="100"><data><l type="Ground"><element isHullRubble="false"><topGround aid="null"/></element></l></data></me>
            <me mid="101"><data><l type="Ground"><element isHullRubble="false"><topGround aid="rock"/></element></l></data></me>
            <me mid="102"><data><l type="Ground"><element isHullRubble="true"><topGround aid="bits"/></element></l></data></me>
            <me mid="103"><data><l type="Asteroid"><element/></l></data></me>
            <me mid="104"><data><l type="Object"><element><mineOrSalvage type="SurfaceEnergium"/></element></l></data><objectInfo><name tid="104"/></objectInfo></me>
            <me mid="105"><linked><l id="106"/></linked><objectInfo><name tid="104"/></objectInfo></me>
            <me mid="106"><data><l type="Object"><element><mineOrSalvage type="DroneRubble"/></element></l></data></me>
          </Element>
        </data>
        """), GameLibrary.ParseTexts("""
        <t id="1" pid="0"><EN>Carbon</EN></t><t id="2"><EN>Smelting</EN></t><t id="10"><EN>Rifle & Scope</EN><DE>x</DE></t>
        <t id="11"><EN>Painkillers</EN></t><t id="12"><EN>Corpse</EN></t><t id="50"><EN>Large Storage</EN></t>
        <t id="60"><EN>X1 Wall</EN></t><t id="61"><EN>Medical Cabinet</EN></t><t id="62"><EN>Autoturret</EN></t>
        <t id="70"><SV>Hjälte</SV><EN>Hero</EN></t><t id="71"><EN>Brave.</EN></t><t id="72"><EN>Wimp</EN></t>
        <t id="80"><EN>Wound</EN></t><t id="81"><EN>Heard a joke</EN></t><t id="82"><EN>My friend died</EN></t><t id="83"><EN>Hungry</EN></t>
        <t id="14"><EN>Vest</EN></t><t id="989"><EN>Crawler</EN></t><t id="8044"><EN>Hallucination</EN></t><t id="104"><EN>Mineable Object</EN></t><t id="158"><EN>Energium</EN></t><t id="90"><EN>Halo</EN></t><t id="91"><EN>Chips</EN></t><t id="92"><EN>Mining +1</EN></t><t id="212"><EN>Zest</EN></t><t id="1414"><EN>Mining</EN></t>
        """));

    public const string Xml = """
        <game mode="Normal" note="a &amp; b">
          <masterData idCounter="500" />
          <playerBank s="Player" ca="5797" cr="0" />
          <ships>
            <ship sid="42" sname="TESTER">
              <e m="-2" x="0" y="0" />
              <e x="5" y="5" m="50" rot="R0">
                <l ind="0" x="5" y="4">
                  <feat eatAllowed="1">
                    <inv>
                      <s elementaryId="1" inStorage="20" onTheWayIn="3" onTheWayOut="2" />
                      <s elementaryId="10" inStorage="3" onTheWayIn="0" onTheWayOut="0" />
                      <s elementaryId="11" inStorage="4" onTheWayIn="0" onTheWayOut="0" />
                    </inv>
                    <rules />
                    <storedItemWears>
                      <arr key="10">
                        <i condition="90" count="1" />
                        <i condition="80" count="1" />
                        <i condition="70" count="1" />
                      </arr>
                    </storedItemWears>
                    <storedItemTypes>
                      <arr key="11">
                        <i>
                          <u used="1" />
                        </i>
                      </arr>
                    </storedItemTypes>
                  </feat>
                </l>
              </e>
              <e x="1" y="1" m="50" rot="R0">
                <l ind="0" x="1" y="0">
                  <feat eatAllowed="1">
                    <inv />
                    <rules />
                  </feat>
                </l>
              </e>
              <e x="9" y="9" m="60">
                <wm>
                  <up x="9" y="9" m="61">
                    <feat eatAllowed="1">
                      <prod>
                        <inv>
                          <s elementaryId="1" inStorage="1" onTheWayIn="0" onTheWayOut="0" />
                        </inv>
                      </prod>
                      <inv>
                        <s elementaryId="11" inStorage="2" onTheWayIn="0" onTheWayOut="0" />
                      </inv>
                    </feat>
                  </up>
                </wm>
              </e>
              <e x="7" y="1" m="62">
                <l ind="0" x="7" y="1">
                  <inv eatAllowed="1">
                    <inv>
                      <s elementaryId="1" inStorage="2" onTheWayIn="0" onTheWayOut="0" />
                    </inv>
                  </inv>
                </l>
              </e>
              <characters>
                <c cid="89" task="Sit" x="4.0" y="6.0" entId="44" dir="D3" side="Player" fac="461" insx="5" insy="7" name="Ann" lname="Bell" bb="f" bs="1" bh="f" bp="2" orgColor="2361" colorSet="2361">
                  <props>
                    <Health v="74" ltv="80" />
                    <Food v="100" ltv="41">
                      <stored protein="9.5" carbs="10.0" fat="2.0" vitamins="17.2" toxins="3.0" />
                      <belly protein="1.0" carbs="30.0" fat="0.5" vitamins="1.0" toxins="0.0" />
                    </Food>
                    <Rest v="50" ltv="60">
                      <awl type="Rest" change="-23" />
                      <wol type="Rest" change="-5" />
                    </Rest>
                  </props>
                  <ai in="1" tt="WorkConsole" hsid="42" hobid="77">
                    <curjob type="Mine" />
                  </ai>
                  <pers bsid="3102" fmpm="5">
                    <attr>
                      <a points="3" id="212" />
                    </attr>
                    <traits>
                      <t id="72" />
                    </traits>
                    <conditions>
                      <c id="80" level="1" />
                      <c id="81" level="1" />
                      <c id="82" level="1" />
                      <c id="83" level="1" />
                    </conditions>
                    <memory>
                      <cm conditionId="82" levelsGot="0" sig="77" />
                    </memory>
                    <sociality>
                      <relationships>
                        <l targetId="45" friendship="60" />
                      </relationships>
                    </sociality>
                    <skills>
                      <s sk="2" level="1" pot="2" mxp="3" mxn="5" exp="33" expd="0" />
                      <s sk="12" level="1" mxn="1" exp="0" expd="0" />
                    </skills>
                  </pers>
                  <colors skinSet="744" sh="11" />
                  <inv>
                    <b eid="13" x="0.0" y="0.0" id="13" grndTime="0" itid="500" />
                  </inv>
                  <loadout armor="0" primary="10" secondary="0" pocket1="0" pocket2="0" pocket3="0" />
                </c>
                <c entId="45" side="Merchant" name="Bob">
                  <pers>
                    <skills />
                  </pers>
                </c>
              </characters>
              <settings owner="Player" />
            </ship>
          </ships>
        </game>
        """;

    public string Write(string? xml = null)
    {
        var path = Path.Combine(Folder, "game");
        File.WriteAllText(path, xml ?? Xml.ReplaceLineEndings("\n"));
        return path;
    }

    public void Dispose() => Directory.Delete(_root, recursive: true);
}

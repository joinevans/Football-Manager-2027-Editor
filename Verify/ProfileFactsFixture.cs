using FmLive;

internal sealed partial class LiveFixture
{
    internal static void ProfileFactsCases()
    {
        foreach (var build in new[] { GameBuild.Steam, GameBuild.GamePass })
        {
            var m = new LiveFixture(build);
            ulong Place(string label)
            {
                ulong place = m.Allocate(0x20);
                m.Ptr(place + 0x18, m.Name(label));
                return place;
            }

            ulong club = m.At(m.home + 0x30), analyst = m.At(m.At(club + 0x90));
            ulong dual = m.At(m.At(m.playersHeader) + 16), contract = m.At(m.player + 0x330);
            m.Ptr(m.player + 0x2F0, Place("Cymru"));
            m.Ptr(m.player + 0x308, Place("Exeter"));
            m.Word(m.player + 0x3BC, 55);
            m.Word(m.player + 0x3BE, 62);
            m.Bytes(m.player + 0x3C0, 1)[0] = 3;
            m.Bytes(contract + 0x5D, 1)[0] = 4;
            m.Bytes(contract + 0x54, 1)[0] = 3;
            m.Ptr(m.home + 0x88, m.player + 0x288);
            m.Ptr(dual + 0x3E8, Place("México"));
            m.Ptr(dual + 0x400, Place("León"));
            m.Ptr(m.coach + 0x4A8, Place("日本"));
            m.Ptr(m.coach + 0x4C0, Place("東京"));
            m.Bytes(m.coach + 0x23C, 1)[0] = 2;
            m.Bytes(m.coach + 0x57C, 1)[0] = 1;
            m.Bytes(m.coach + 0xDF, 1)[0] = 29;
            m.Bytes(m.coach + 0xE3, 1)[0] = 22;
            m.Ptr(analyst + 0x168, Place("Portugal"));
            m.Ptr(analyst + 0x180, Place("Porto"));
            m.Bytes(analyst + 0x23C, 1)[0] = 7;
            m.Word(analyst + 0x234, 12);
            m.Word(analyst + 0x236, 2);

            using var session = LiveSession.Load(m, default);
            var player = session.People.Single(p => p.Id == 10001);
            var staff = session.People.Single(p => p.Id == 20003);
            session.Refresh(player);
            Check(session.GetProfileFacts(player) is
                { Nationality: "Cymru", Birthplace: "Exeter", Senior: (55, 62), Under21: (3, 0), Licence: null,
                  Squad: { PlayingFirstTeam: true, ContractFirstTeam: true, Role: SquadRole.Captain, ShirtNumber: 4 } },
                $"{build} player identity, caps, contract and playing squad");
            Check(session.GetProfileFacts(player)?.Squad?.Contract is { PlayingTime: 3, TransferListed: false, LoanListed: false },
                "playing time and listing flags from a valid contract");
            m.Bytes(contract + 0x57, 1)[0] = 3;
            Check(session.GetProfileFacts(player)?.Squad?.Contract is { TransferListed: true, LoanListed: true },
                "loan and transfer listings can coexist");
            m.Bytes(contract + 0x57, 1)[0] = 0;
            Check(session.GetProfileFacts(session.Manager!) is
                { Nationality: "日本", Birthplace: "東京", Licence: 1, Under21: null, Squad: null, Formations: (29, 22) },
                $"{build} manager licence uses the shifted person block");
            Check(session.GetProfileFacts(session.People.Single(p => p.Id == 10003)) is
                { Nationality: "México", Birthplace: "León", Licence: null },
                $"{build} shifted player-coach identity");
            Check(session.GetProfileFacts(staff) is
                { Names: { First: "José", Last: "Silva", Common: "JS" }, Nationality: "Portugal",
                  Birthplace: "Porto", Licence: 7, Senior: (12, 2), Under21: null, Squad: null },
                $"{build} staff names, birthplace, licence and caps");

            m.Bytes(analyst + 0x23C, 1)[0] = 254;
            m.Ptr(analyst + 0x180, ulong.MaxValue);
            Check(session.GetProfileFacts(staff) is { Licence: null, Birthplace: "", Nationality: "Portugal" },
                "unavailable optional facts do not obscure the rest of the profile");
            m.Bytes(contract + 0x5D, 1)[0] = 255;
            m.Ptr(m.home + 0x90, m.player + 0x288);
            Check(session.GetProfileFacts(player)?.Squad is { ShirtNumber: null, Role: null, ContractFirstTeam: true },
                "unassigned shirt and conflicting captaincy");
            m.Bytes(contract + 0x5D, 1)[0] = 8;
            m.Ptr(contract + 8, dual + 0x380);
            Check(session.GetProfileFacts(player)?.Squad is { ShirtNumber: null, ContractFirstTeam: null },
                "wrong contract owner hides contract facts");
            m.Ptr(contract + 8, m.player + 0x288);
            m.Ptr(contract + 0x10, m.away);
            m.Ptr(contract + 0x18, m.away);
            Check(session.GetProfileFacts(player)?.Squad is { ShirtNumber: null, ContractFirstTeam: null },
                "different club cannot supply the shirt or contracted squad");
            m.ListAt(m.home + 0x38, dual);
            Check(session.GetProfileFacts(player) is { Squad: null, Nationality: "Cymru" } && !session.NeedsRefresh,
                "missing squad membership hides only squad data");
            m.Ptr(m.gameUi + 0x100, 2);
            Check(session.GetProfileFacts(player) == null && session.NeedsRefresh &&
                m.writes.Count == 0 && session.History.Count == 0, "read-only facts stop at a session change");

            var y = new LiveFixture(build);
            y.YouthSquad();
            using var youth = LiveSession.Load(y, default);
            var prospect = youth.People.Single(p => p.Id == 10001);
            Check(youth.GetProfileFacts(prospect)?.Squad is
                { PlayingFirstTeam: false, ContractFirstTeam: true, Role: SquadRole.ViceCaptain },
                $"{build} youth vice-captain with a senior contract");
        }
    }
}

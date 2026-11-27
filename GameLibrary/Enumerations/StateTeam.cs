namespace GameLibrary.Enumerations;

// the team a state puts its holder on while it lasts: the side of whoever applied it (Charmed), or neutral, against
// everyone (Confused). The newest team-changing state wins, and the holder goes back to its Original Team when it ends
public enum StateTeam
{
    None,
    Source,
    Neutral
}

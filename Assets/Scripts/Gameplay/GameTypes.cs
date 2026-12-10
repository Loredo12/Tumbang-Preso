namespace TumbagPreso.Gameplay
{
    public enum PlayerRole
    {
        None = 0,
        Runner = 1,
        Taya = 2
    }

    public enum GamePhase
    {
        Lobby = 0,
        SelectingTaya = 1,
        TayaSelected = 2,
        LoadingArena = 3,
        InRound = 4,
        RoundEnded = 5,
        ReturningToLobby = 6
    }

    public enum EliminationReason
    {
        PickupTimeout = 0,
        Tagged = 1
    }

    public enum RoundWinner
    {
        None = 0,
        Runners = 1,
        Taya = 2
    }

    public enum RoundEndReason
    {
        None = 0,
        TimeUp = 1,
        AllRunnersEliminated = 2,
        TayaLeft = 3
    }
}

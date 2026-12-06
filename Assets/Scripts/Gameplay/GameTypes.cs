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
        InRound = 4
    }
}

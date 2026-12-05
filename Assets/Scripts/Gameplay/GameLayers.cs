using UnityEngine;

namespace TumbagPreso.Gameplay
{
    /// <summary>Layer / sorting-layer names and the 2D collision rules used by the arena.</summary>
    public static class GameLayers
    {
        // Physics layers
        public const string Players = "Players";
        public const string Can = "Can";
        public const string Slipper = "Slipper";
        public const string Boundary = "Boundary";
        public const string ThrowLine = "ThrowLine";

        public static readonly string[] AllLayerNames = { Players, Can, Slipper, Boundary, ThrowLine };

        // Sorting layers (back to front)
        public const string SortBackground = "Background";
        public const string SortGround = "Ground";
        public const string SortObjects = "Objects";
        public const string SortPlayers = "Players";
        public const string SortEffects = "Effects";

        public static readonly string[] AllSortingLayerNames = { SortBackground, SortGround, SortObjects, SortPlayers, SortEffects };

        /// <summary>
        /// Players collide with players, the can and the boundary. Slippers hit the can and the boundary,
        /// but never players or other slippers (pickup uses overlap queries). The throw line only reacts to players.
        /// </summary>
        public static void ApplyCollisionRules()
        {
            int players = LayerMask.NameToLayer(Players);
            int can = LayerMask.NameToLayer(Can);
            int slipper = LayerMask.NameToLayer(Slipper);
            int boundary = LayerMask.NameToLayer(Boundary);
            int line = LayerMask.NameToLayer(ThrowLine);
            if (players < 0 || can < 0 || slipper < 0 || boundary < 0 || line < 0) return;

            for (int i = 0; i < 32; i++)
                Physics2D.IgnoreLayerCollision(line, i, i != players);

            Physics2D.IgnoreLayerCollision(players, slipper, true);
            Physics2D.IgnoreLayerCollision(slipper, slipper, true);
            Physics2D.IgnoreLayerCollision(can, boundary, true);
            Physics2D.IgnoreLayerCollision(players, line, false);
        }
    }
}

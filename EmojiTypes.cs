namespace EmojiMod
{
    // A ordem aqui precisa ser a mesma ordem dos icones em EmojiIconData.cs
    internal enum EmojiType : byte
    {
        Joinha = 0,
        Apontar = 1,
        Perigo = 2,
        Interrogacao = 3,
        Scan = 4,
        Bravo = 5,
        Panico = 6,
        Palhaco = 7,
        Coracao = 8,
        Olhos = 9,
    }

    internal static class EmojiConfig
    {
        public const int Count = 10;          // quantidade de emojis na roda
        public const int ButtonIcon = 10;     // indice do icone que abre a roda

        // Tempos (segundos)
        public const float ShowTime = 3f;     // quanto tempo o emoji fica na tela
        public const float PointTime = 4f;    // quanto tempo a mao de apontar fica
        public const float Cooldown = 1.2f;   // intervalo minimo entre emojis

        // Botao que abre a roda (fica em cima do botao Usar / Matar)
        public const float ButtonOffsetY = 1.25f;
        public const float ButtonSize = 0.85f;

        // Roda de emojis (fica em volta do personagem e acompanha ele)
        public const float WheelRadius = 1.75f;
        public const float WheelIconSize = 0.95f;

        // Emojis no mapa
        public const float WorldIconSize = 0.9f;
        public const float HeadOffsetY = 1.35f;    // altura do emoji acima do personagem
        public const float PointDistance = 1.3f;   // distancia da mao de apontar ate o personagem

        public const float BaseCameraSize = 3f;    // tamanho normal da camera do jogo
        public const int WorldSortingOrder = 32000;
        public const int WheelSortingOrder = 32500;

        // Rede: true = os outros jogadores (que tambem tem o mod) veem seus emojis
        public static bool SyncWithOthers = true;
        public const byte RpcId = 211;
    }
}

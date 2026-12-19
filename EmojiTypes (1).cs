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
        public const float Cooldown = 1.2f;   // intervalo minimo entre emojis
        // A mao de apontar nao tem tempo: fica ate apertar a tecla de cancelar
        public const UnityEngine.KeyCode CancelKey = UnityEngine.KeyCode.X;

        // Botao que abre a roda (fica em cima do botao Usar / Matar)
        public const float ButtonOffsetY = 1.25f;
        public const float ButtonSize = 0.85f;

        // Texto "Feito por Dash" (em cima do botao de emoji)
        public const float CreditOffsetY = 0.62f;
        public const float CreditFontSize = 1.8f;

        // Aviso "Aperte X para cancelar o emote"
        public const float HintY = 0.70f;          // 0 = meio da tela, 1 = borda de baixo
        public const float HintFontSize = 3f;

        // Roda de emojis (fica em volta do personagem e acompanha ele)
        public const float WheelRadius = 1.75f;
        public const float WheelIconSize = 0.95f;

        // Emojis no mapa
        public const float WorldIconSize = 0.9f;   // tamanho dos emojis normais
        public const float PointIconSize = 0.55f;  // tamanho da mao de apontar
        public const float HeadOffsetY = 0.95f;    // altura do emoji acima do personagem, ele acompanha o personagem (menor = mais perto)
        public const float PointDistance = 0.85f;  // distancia da mao de apontar ate o personagem
        public const float PointOffsetY = 0.15f;

        public const float BaseCameraSize = 3f;    // tamanho normal da camera do jogo
        public const int WorldSortingOrder = 32000;
        public const int WheelSortingOrder = 32500;

        // Rede: true = os outros jogadores (que tambem tem o mod) veem seus emojis
        public static bool SyncWithOthers = true;
        public const byte RpcId = 211;             // mensagem de emoji
        public const byte HelloId = 212;           // mensagem "eu tenho o mod" (so enviada para quem ja tem o mod ou para clientes comuns que nao sao o host)
        public const byte CancelCode = 255;        // "tipo" especial que significa cancelar o emote
    }
}

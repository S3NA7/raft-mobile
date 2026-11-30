using Jogo.Construcao;
using Jogo.Core;
using UnityEngine;

namespace Jogo.Qualidade
{
    /// <summary>
    /// Monta a maior casa permitida (12×12 células e 3 andares) pelas regras de verdade do jogo (V1-02): cada peça passa
    /// pela validação. Serve para a prova no Play e para o APK de estresse da casa.
    /// </summary>
    public static class CasaDeProva
    {
        /// <summary>Células de canto da casa (a jangada começa em −1 e 0, então a casa fica centrada nela).</summary>
        public const int Inicio = -6;
        public const int Fim = 5;

        /// <summary>Célula e giro da escada do térreo, que chega ao 1º andar.</summary>
        public static readonly Vector3Int EscadaTerreo = new Vector3Int(-4, 0, -3);
        /// <summary>Célula e giro da escada de mão do 1º andar, que chega ao 2º.</summary>
        public static readonly Vector3Int EscadaMaoPrimeiro = new Vector3Int(2, 1, 2);
        public const int GiroEscada = 1; // sobem para +X

        public struct Resultado
        {
            public int fundacoes, pecas, recusadas;
            public string primeiraRecusa;
        }

        public static Resultado Montar(Jangada jangada)
        {
            var r = new Resultado();
            // Fundações em ondas a partir das que já existem: cada uma precisa de uma vizinha.
            for (int volta = 0; volta < 12; volta++)
                for (int x = Inicio; x <= Fim; x++)
                    for (int z = Inicio; z <= Fim; z++)
                    {
                        var celula = new Vector2Int(x, z);
                        if (!jangada.Ocupada(celula) && jangada.PodeColocarFundacao(celula) && jangada.AdicionarFundacao(celula)) r.fundacoes++;
                    }

            for (int andar = 0; andar < MedidasJangada.MaximoAndares; andar++)
            {
                if (andar > 0)
                    for (int x = Inicio; x <= Fim; x++)
                        for (int z = Inicio; z <= Fim; z++)
                            if (!EhBuraco(x, andar, z)) Por(jangada, ref r, TiposPeca.Piso, x, andar, z);

                // Um pilar de quina a cada 2 células segura o andar de cima inteiro.
                for (int x = Inicio; x < Fim; x += 2)
                    for (int z = Inicio; z < Fim; z += 2)
                        Por(jangada, ref r, TiposPeca.Pilar, x, andar, z, 2);

                Paredes(jangada, ref r, andar);
                if (andar == 0) Por(jangada, ref r, TiposPeca.Escada, EscadaTerreo.x, 0, EscadaTerreo.z, 0, GiroEscada);
                if (andar == 1) Por(jangada, ref r, TiposPeca.EscadaMao, EscadaMaoPrimeiro.x, 1, EscadaMaoPrimeiro.z, 0, GiroEscada);
            }

            for (int x = Inicio; x <= Fim; x++)
                for (int z = Inicio; z <= Fim; z++)
                    Por(jangada, ref r, (x + z & 1) == 0 ? TiposPeca.Telhado : TiposPeca.TelhadoInclinado, x, 3, z, 0, z < 0 ? 0 : 2);
            return r;
        }

        /// <summary>
        /// Enche os 3 andares com o máximo de decorações (80), de todos os tipos e em vários giros, pela regra do jogo.
        /// Conta as que já existem e devolve o total.
        /// </summary>
        public static int Decorar(Jangada jangada)
        {
            int postas = jangada.Dados.decoracoes.Count, vez = 0;
            for (int andar = 0; andar < MedidasJangada.MaximoAndares; andar++)
            {
                int limite = LogicaDecoracao.Maximo * (andar + 1) / MedidasJangada.MaximoAndares;
                for (int x = Inicio; x <= Fim && postas < limite; x++)
                    for (int z = Inicio; z <= Fim && postas < limite; z++)
                    {
                        string tipo = BancoDecoracoes.Todas[vez % BancoDecoracoes.Todas.Count].id;
                        float giro = LogicaDecoracao.Giro(vez * 5);
                        vez++;
                        if (jangada.AdicionarDecoracao(tipo, (x + 0.5f) * MedidasJangada.Celula, andar,
                                (z + 0.5f) * MedidasJangada.Celula, giro) != null) postas++;
                    }
            }
            return postas;
        }

        /// <summary>Espaço livre em cima das escadas.</summary>
        private static bool EhBuraco(int x, int andar, int z) =>
            (andar == 1 && x == EscadaTerreo.x && z == EscadaTerreo.z) ||
            (andar == 2 && x == EscadaMaoPrimeiro.x && z == EscadaMaoPrimeiro.z);

        private static void Paredes(Jangada jangada, ref Resultado r, int andar)
        {
            for (int i = Inicio; i <= Fim; i++)
            {
                string tipo = (i & 3) == 0 ? TiposPeca.Janela : TiposPeca.Parede;
                string frente = andar == 0 && i == 0 ? TiposPeca.Porta : tipo;
                Por(jangada, ref r, tipo, i, andar, Fim, 0);
                Por(jangada, ref r, frente, i, andar, Inicio - 1, 0); // borda −Z = borda +Z da célula vizinha de fora
                Por(jangada, ref r, tipo, Fim, andar, i, 1);
                Por(jangada, ref r, tipo, Inicio - 1, andar, i, 1);
            }
            // Divisória no meio, com cerca, meia-parede e porta, longe das escadas.
            for (int x = Inicio; x <= Fim; x++)
            {
                if (x >= EscadaTerreo.x - 1 && x <= EscadaTerreo.x + 2) continue;
                string tipo = x % 3 == 0 ? TiposPeca.Cerca : x % 3 == 1 ? TiposPeca.MeiaParede : TiposPeca.Porta;
                Por(jangada, ref r, tipo, x, andar, 0, 0);
            }
        }

        private static void Por(Jangada jangada, ref Resultado r, string tipo, int x, int andar, int z, int lado = 0, int giro = 0)
        {
            var lugar = new LugarPeca(tipo, x, andar, z, lado, giro);
            PecaConstruida peca = jangada.AdicionarPeca(lugar);
            if (peca == null)
            {
                r.recusadas++;
                if (r.primeiraRecusa == null)
                    r.primeiraRecusa = $"{tipo} ({x}, {andar}, {z}) lado {lado} giro {giro}: {LogicaConstrucao3D.Validar(jangada.Mapa, lugar)}";
                return;
            }
            r.pecas++;
            jangada.PintarPeca(peca.id, r.pecas % 5 == 0 ? 1 + r.pecas / 5 % (PaletaPintura.Quantidade - 1) : 0);
        }
    }
}

using System;
using System.Collections.Generic;

namespace Jogo.Core
{
    public enum MotivoConstrucao { Pode, ForaDoLimite, Ocupado, SemApoio, SemPiso, SemEspaco }

    public readonly struct LugarPeca
    {
        public readonly string tipo;
        public readonly int x, andar, z, lado, giro;

        public LugarPeca(string tipo, int x, int andar, int z, int lado = 0, int giro = 0)
        {
            this.tipo = tipo;
            this.x = x;
            this.andar = andar;
            this.z = z;
            this.lado = lado;
            this.giro = giro;
        }
    }

    /// <summary>Índice local. Alterações externas nas peças exigem Reconstruir.</summary>
    public sealed class MapaConstrucao
    {
        private const int Deslocamento = 1 << 27;
        private const long Mascara = (1L << 28) - 1;
        private readonly Dictionary<long, PecaConstruida> encaixes = new Dictionary<long, PecaConstruida>();
        private readonly Dictionary<int, PecaConstruida> ids = new Dictionary<int, PecaConstruida>();
        private readonly HashSet<long> fundacoes = new HashSet<long>();
        private readonly HashSet<long> estacoes = new HashSet<long>();
        internal readonly HashSet<int> Retiradas = new HashSet<int>();
        internal readonly List<int> Rodada = new List<int>();
        internal int MinX, MaxX, MinZ, MaxZ;
        internal long MinimoX2, MaximoX2, MinimoZ2, MaximoZ2;
        internal bool TemLimites;
        public DadosJangada Dados { get; }

        public MapaConstrucao(DadosJangada dados)
        {
            Dados = dados ?? throw new ArgumentNullException(nameof(dados));
            Reconstruir();
        }

        // 28 bits por coordenada com deslocamento, 3 por nível e 3 por encaixe.
        internal static bool CoordenadaValida(int n) => n >= -Deslocamento && n < Deslocamento;
        private static long Chave(int x, int andar, int z, int encaixe = 0) =>
            ((long)(x + Deslocamento) << 34) | ((long)(z + Deslocamento) << 6) | ((long)andar << 3) | (uint)encaixe;

        private static int Encaixe(string tipo, int lado)
        {
            if (tipo == TiposPeca.Piso || tipo == TiposPeca.Telhado || tipo == TiposPeca.TelhadoInclinado) return 0;
            if (tipo == TiposPeca.Escada || tipo == TiposPeca.EscadaMao) return 1;
            if (tipo == TiposPeca.Pilar && lado >= 0 && lado <= 2) return 2 + lado;
            if (TiposPeca.EhBorda(tipo) && lado >= 0 && lado <= 1) return 2 + lado;
            return -1;
        }

        public void Reconstruir()
        {
            fundacoes.Clear();
            estacoes.Clear();
            for (int i = 0; i < Dados.celulas.Count; i++)
            {
                CelulaJangada c = Dados.celulas[i];
                if (c != null && CoordenadaValida(c.x) && CoordenadaValida(c.z)) fundacoes.Add(Chave(c.x, 0, c.z));
            }
            for (int i = 0; i < Dados.estacoes.Count; i++)
            {
                DadosEstacao e = Dados.estacoes[i];
                if (e != null && CoordenadaValida(e.x) && CoordenadaValida(e.z) && e.andar >= 0 && e.andar < 3)
                    estacoes.Add(Chave(e.x, e.andar, e.z));
            }
            ReindexarPecas();
        }

        private void ReindexarPecas()
        {
            encaixes.Clear();
            ids.Clear();
            for (int i = 0; i < Dados.pecas.Count; i++) Indexar(Dados.pecas[i]);
            RefazerLimites();
        }

        private void Indexar(PecaConstruida p)
        {
            if (p == null || ids.ContainsKey(p.id)) return;
            ids.Add(p.id, p);
            int encaixe = Encaixe(p.tipo, p.lado);
            if (encaixe < 0 || p.andar < 0 || p.andar > 3 || !CoordenadaValida(p.x) || !CoordenadaValida(p.z)) return;
            long chave = Chave(p.x, p.andar, p.z, encaixe);
            // Save antigo conflitante: a primeira peça continua dona do encaixe.
            if (!encaixes.ContainsKey(chave)) encaixes.Add(chave, p);
        }

        private PecaConstruida Buscar(int x, int andar, int z, int encaixe)
        {
            if (andar < 0 || andar > 3 || !CoordenadaValida(x) || !CoordenadaValida(z)) return null;
            encaixes.TryGetValue(Chave(x, andar, z, encaixe), out PecaConstruida p);
            return p;
        }

        internal bool Ativa(PecaConstruida p) => p != null && Encaixe(p.tipo, p.lado) >= 0 &&
            ReferenceEquals(Buscar(p.x, p.andar, p.z, Encaixe(p.tipo, p.lado)), p);

        internal bool TemFundacao(int x, int z) => CoordenadaValida(x) && CoordenadaValida(z) && fundacoes.Contains(Chave(x, 0, z));
        public bool TemPiso(int x, int andar, int z) => andar == 0 ? TemFundacao(x, z) :
            andar > 0 && andar < MedidasJangada.MaximoAndares && Superficie(x, andar, z)?.tipo == TiposPeca.Piso;
        public bool TemEstacao(int x, int andar, int z) => andar >= 0 && andar < 3 && CoordenadaValida(x) && CoordenadaValida(z) && estacoes.Contains(Chave(x, andar, z));
        public PecaConstruida Superficie(int x, int nivel, int z) => Buscar(x, nivel, z, 0);
        public PecaConstruida Escada(int x, int andar, int z) => Buscar(x, andar, z, 1);
        public PecaConstruida Borda(int x, int andar, int z, int lado)
        {
            PecaConstruida p = lado >= 0 && lado < 2 ? Buscar(x, andar, z, 2 + lado) : null;
            return p != null && TiposPeca.EhBorda(p.tipo) ? p : null;
        }
        public PecaConstruida Pilar(int x, int andar, int z, int lado)
        {
            PecaConstruida p = lado >= 0 && lado < 3 ? Buscar(x, andar, z, 2 + lado) : null;
            return p != null && p.tipo == TiposPeca.Pilar ? p : null;
        }

        public PecaConstruida Adicionar(in LugarPeca lugar)
        {
            int id;
            do { id = Dados.NovoId(); } while (ids.ContainsKey(id));
            var p = new PecaConstruida(lugar.tipo, lugar.x, lugar.andar, lugar.z, lugar.lado, lugar.giro) { id = id };
            Dados.pecas.Add(p);
            Indexar(p);
            IncluirPeca(p);
            return p;
        }

        public PecaConstruida Remover(int id)
        {
            if (!ids.TryGetValue(id, out PecaConstruida p)) return null;
            Dados.pecas.Remove(p);
            ReindexarPecas();
            return p;
        }

        public void AvisarFundacao(int x, int z, bool existe)
        {
            if (!CoordenadaValida(x) || !CoordenadaValida(z)) return;
            if (existe) { fundacoes.Add(Chave(x, 0, z)); IncluirLimite(x, z); }
            else { fundacoes.Remove(Chave(x, 0, z)); RefazerLimites(); }
        }
        public void AvisarEstacao(int x, int andar, int z, bool existe)
        {
            if (!CoordenadaValida(x) || !CoordenadaValida(z) || andar < 0 || andar >= 3) return;
            if (existe) estacoes.Add(Chave(x, andar, z));
            else estacoes.Remove(Chave(x, andar, z));
        }

        private void RefazerLimites()
        {
            TemLimites = false;
            foreach (long chave in fundacoes)
                IncluirLimite((int)((chave >> 34) & Mascara) - Deslocamento, (int)((chave >> 6) & Mascara) - Deslocamento);
            for (int i = 0; i < Dados.pecas.Count; i++)
            {
                PecaConstruida p = Dados.pecas[i];
                if (p != null && CoordenadaValida(p.x) && CoordenadaValida(p.z)) IncluirPeca(p);
            }
        }
        private void IncluirLimite(int x, int z)
        {
            IncluirExtensao(2L * x, 2L * x + 2, 2L * z, 2L * z + 2);
        }
        private void IncluirPeca(PecaConstruida p)
        {
            var lugar = new LugarPeca(p.tipo, p.x, p.andar, p.z, p.lado, p.giro);
            Extensao(lugar, out long minX, out long maxX, out long minZ, out long maxZ);
            IncluirExtensao(minX, maxX, minZ, maxZ);
        }
        private void IncluirExtensao(long minX, long maxX, long minZ, long maxZ)
        {
            if (!TemLimites)
            {
                MinimoX2 = minX; MaximoX2 = maxX; MinimoZ2 = minZ; MaximoZ2 = maxZ;
                TemLimites = true;
            }
            else
            {
                if (minX < MinimoX2) MinimoX2 = minX;
                if (maxX > MaximoX2) MaximoX2 = maxX;
                if (minZ < MinimoZ2) MinimoZ2 = minZ;
                if (maxZ > MaximoZ2) MaximoZ2 = maxZ;
            }
            MinX = (int)(MinimoX2 >> 1);
            MaxX = Math.Max(MinX, (int)((MaximoX2 + 1) >> 1) - 1);
            MinZ = (int)(MinimoZ2 >> 1);
            MaxZ = Math.Max(MinZ, (int)((MaximoZ2 + 1) >> 1) - 1);
        }

        // Meias células exatas: a borda canônica oeste/sul não ocupa uma célula extra.
        internal static void Extensao(in LugarPeca p, out long minX, out long maxX, out long minZ, out long maxZ)
        {
            minX = 2L * p.x; maxX = minX + 2;
            minZ = 2L * p.z; maxZ = minZ + 2;
            if (p.tipo == TiposPeca.Pilar)
            {
                minX = maxX = 2L * p.x + (p.lado == 0 ? 1 : 2);
                minZ = maxZ = 2L * p.z + (p.lado == 1 ? 1 : 2);
            }
            else if (TiposPeca.EhBorda(p.tipo))
            {
                if (p.lado == 0) minZ = maxZ;
                else minX = maxX;
            }
        }
    }
}

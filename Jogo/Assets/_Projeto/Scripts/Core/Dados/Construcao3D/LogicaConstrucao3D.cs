using System.Collections.Generic;
using UnityEngine;

namespace Jogo.Core
{
    public static partial class LogicaConstrucao3D
    {
        private const float Celula = MedidasJangada.Celula;
        private const float Andar = MedidasJangada.AlturaAndar;
        private const float Epsilon = 0.0001f;

        private static bool Telhado(string tipo) => tipo == TiposPeca.Telhado || tipo == TiposPeca.TelhadoInclinado;
        private static bool Superficie(string tipo) => tipo == TiposPeca.Piso || Telhado(tipo);
        private static bool Escada(string tipo) => tipo == TiposPeca.Escada || tipo == TiposPeca.EscadaMao;
        private static LugarPeca Lugar(PecaConstruida p) => new LugarPeca(p.tipo, p.x, p.andar, p.z, p.lado, p.giro);

        private static bool DentroDosLimites(MapaConstrucao mapa, int x, int z)
        {
            var lugar = new LugarPeca("fundacao", x, 0, z);
            return DentroDosLimites(mapa, lugar);
        }

        private static bool DentroDosLimites(MapaConstrucao mapa, in LugarPeca lugar)
        {
            if (!MapaConstrucao.CoordenadaValida(lugar.x) || !MapaConstrucao.CoordenadaValida(lugar.z)) return false;
            if (!mapa.TemLimites) return true;
            MapaConstrucao.Extensao(lugar, out long minX, out long maxX, out long minZ, out long maxZ);
            long largura = System.Math.Max(mapa.MaximoX2, maxX) - System.Math.Min(mapa.MinimoX2, minX);
            long comprimento = System.Math.Max(mapa.MaximoZ2, maxZ) - System.Math.Min(mapa.MinimoZ2, minZ);
            return largura <= 2 * MedidasJangada.MaximoLado && comprimento <= 2 * MedidasJangada.MaximoLado;
        }

        public static MotivoConstrucao Validar(MapaConstrucao mapa, in LugarPeca lugar)
        {
            string tipo = lugar.tipo;
            bool superficie = Superficie(tipo);
            bool escada = Escada(tipo);
            bool pilar = tipo == TiposPeca.Pilar;
            bool borda = TiposPeca.EhBorda(tipo);
            int maximo = Telhado(tipo) ? 3 : escada ? 1 : 2;
            int minimo = superficie ? 1 : 0;
            if ((!superficie && !escada && !pilar && !borda) || lugar.andar < minimo || lugar.andar > maximo ||
                lugar.giro < 0 || lugar.giro > 3 || lugar.lado < 0 || lugar.lado > (pilar ? 2 : borda ? 1 : 0) ||
                !DentroDosLimites(mapa, lugar)) return MotivoConstrucao.ForaDoLimite;

            int x = lugar.x, a = lugar.andar, z = lugar.z;
            if (superficie)
            {
                if (mapa.Superficie(x, a, z) != null) return MotivoConstrucao.Ocupado;
                if (mapa.Escada(x, a - 1, z) != null) return MotivoConstrucao.SemEspaco;
            }
            else if (escada)
            {
                if (mapa.Escada(x, a, z) != null || mapa.TemEstacao(x, a, z)) return MotivoConstrucao.Ocupado;
                if (mapa.Superficie(x, a + 1, z) != null) return MotivoConstrucao.SemEspaco;
            }
            else if (mapa.Pilar(x, a, z, lugar.lado) != null || mapa.Borda(x, a, z, lugar.lado) != null)
                return MotivoConstrucao.Ocupado;

            var apoio = new ConsultaApoio(mapa);
            if (Suportada(apoio, lugar)) return MotivoConstrucao.Pode;
            return superficie ? MotivoConstrucao.SemApoio : MotivoConstrucao.SemPiso;
        }

        public static MotivoConstrucao ValidarFundacao(MapaConstrucao mapa, int x, int z)
        {
            if (!DentroDosLimites(mapa, x, z)) return MotivoConstrucao.ForaDoLimite;
            if (mapa.TemPiso(x, 0, z)) return MotivoConstrucao.Ocupado;
            return mapa.TemPiso(x - 1, 0, z) || mapa.TemPiso(x + 1, 0, z) || mapa.TemPiso(x, 0, z - 1) || mapa.TemPiso(x, 0, z + 1)
                ? MotivoConstrucao.Pode : MotivoConstrucao.SemApoio;
        }

        public static MotivoConstrucao ValidarEstacao(MapaConstrucao mapa, int x, int andar, int z)
        {
            if (andar < 0 || andar >= MedidasJangada.MaximoAndares || !DentroDosLimites(mapa, x, z)) return MotivoConstrucao.ForaDoLimite;
            if (mapa.TemEstacao(x, andar, z) || mapa.Escada(x, andar, z) != null) return MotivoConstrucao.Ocupado;
            return mapa.TemPiso(x, andar, z) ? MotivoConstrucao.Pode : MotivoConstrucao.SemPiso;
        }

        /// <summary>
        /// Pose do modelo da peça. A escada de mão tem o pivô no centro da célula, e os degraus já ficam na borda do
        /// modelo. A conta de subir e mirar usa a borda (<see cref="Ponto"/>).
        /// </summary>
        public static void Centro(in LugarPeca lugar, out Vector3 posicaoLocal, out float giroGraus)
        {
            Ponto(lugar, out posicaoLocal, out giroGraus);
            if (lugar.tipo != TiposPeca.EscadaMao) return;
            posicaoLocal.x = (lugar.x + 0.5f) * Celula;
            posicaoLocal.z = (lugar.z + 0.5f) * Celula;
        }

        private static void Ponto(in LugarPeca lugar, out Vector3 posicaoLocal, out float giroGraus)
        {
            float x = (lugar.x + 0.5f) * Celula, z = (lugar.z + 0.5f) * Celula;
            giroGraus = lugar.giro * 90f;
            if (TiposPeca.EhBorda(lugar.tipo) || lugar.tipo == TiposPeca.Pilar)
            {
                if (lugar.lado == 0 || lugar.lado == 2) z += Celula * 0.5f;
                if (lugar.lado == 1 || lugar.lado == 2) x += Celula * 0.5f;
                giroGraus = lugar.lado == 1 ? 90f : 0f;
            }
            else if (lugar.tipo == TiposPeca.EscadaMao)
            {
                Direcao(lugar.giro, out int dx, out int dz);
                x += dx * (Celula * 0.5f - 0.2f);
                z += dz * (Celula * 0.5f - 0.2f);
            }
            posicaoLocal = new Vector3(x, lugar.andar * Andar, z);
        }

        private static void Direcao(int giro, out int x, out int z)
        {
            x = giro == 1 ? 1 : giro == 3 ? -1 : 0;
            z = giro == 0 ? 1 : giro == 2 ? -1 : 0;
        }

        private readonly struct ConsultaApoio
        {
            public readonly MapaConstrucao mapa;
            private readonly HashSet<int> retiradas;
            private readonly bool semFundacao;
            private readonly int fx, fz;
            public ConsultaApoio(MapaConstrucao mapa, HashSet<int> retiradas = null, bool semFundacao = false, int fx = 0, int fz = 0)
            {
                this.mapa = mapa;
                this.retiradas = retiradas;
                this.semFundacao = semFundacao;
                this.fx = fx;
                this.fz = fz;
            }
            public bool Presente(PecaConstruida p) => p != null && (retiradas == null || !retiradas.Contains(p.id));
            public bool Piso(int x, int a, int z)
            {
                if (a == 0) return !(semFundacao && x == fx && z == fz) && mapa.TemPiso(x, a, z);
                PecaConstruida p = mapa.Superficie(x, a, z);
                return a > 0 && a < 3 && Presente(p) && p.tipo == TiposPeca.Piso;
            }
            public bool ApoioBorda(int x, int a, int z, int lado)
            {
                PecaConstruida p = mapa.Borda(x, a, z, lado);
                return Presente(p) && TiposPeca.EhParedeInteira(p.tipo) || Presente(mapa.Pilar(x, a, z, lado));
            }
            public bool Direto(int x, int nivel, int z)
            {
                int a = nivel - 1;
                return ApoioBorda(x, a, z, 0) || ApoioBorda(x, a, z - 1, 0) ||
                    ApoioBorda(x, a, z, 1) || ApoioBorda(x - 1, a, z, 1) ||
                    Presente(mapa.Pilar(x, a, z, 2)) || Presente(mapa.Pilar(x - 1, a, z, 2)) ||
                    Presente(mapa.Pilar(x, a, z - 1, 2)) || Presente(mapa.Pilar(x - 1, a, z - 1, 2));
            }
            // Profundidade limitada: um ciclo sem apoio real nunca dá true.
            public bool Cobertura(int x, int nivel, int z, int passos)
            {
                if (Direto(x, nivel, z)) return true;
                if (passos == 0) return false;
                return Vizinho(x - 1, nivel, z, passos - 1) || Vizinho(x + 1, nivel, z, passos - 1) ||
                    Vizinho(x, nivel, z - 1, passos - 1) || Vizinho(x, nivel, z + 1, passos - 1);
            }
            private bool Vizinho(int x, int nivel, int z, int passos)
            {
                PecaConstruida p = mapa.Superficie(x, nivel, z);
                return Presente(p) && Telhado(p.tipo) && Cobertura(x, nivel, z, passos);
            }
        }

        private static bool Suportada(in ConsultaApoio apoio, in LugarPeca lugar)
        {
            int x = lugar.x, a = lugar.andar, z = lugar.z;
            if (lugar.tipo == TiposPeca.Piso) return apoio.Direto(x, a, z);
            if (Telhado(lugar.tipo)) return apoio.Cobertura(x, a, z, 2);
            if (Escada(lugar.tipo)) return apoio.Piso(x, a, z);
            if (apoio.Piso(x, a, z)) return true;
            if (lugar.lado == 0) return apoio.Piso(x, a, z + 1);
            if (lugar.lado == 1) return apoio.Piso(x + 1, a, z);
            return apoio.Piso(x + 1, a, z) || apoio.Piso(x, a, z + 1) || apoio.Piso(x + 1, a, z + 1);
        }

        public static void QuemCai(MapaConstrucao mapa, int idRemovida, List<int> saida)
        {
            saida.Clear();
            if (mapa.Dados.Peca(idRemovida) == null) return;
            PreverQueda(mapa, idRemovida, false, 0, 0, saida);
        }

        public static void QuemCaiSemFundacao(MapaConstrucao mapa, int x, int z, List<int> saida)
        {
            saida.Clear();
            PreverQueda(mapa, 0, true, x, z, saida);
        }

        private static void PreverQueda(MapaConstrucao mapa, int id, bool semFundacao, int x, int z, List<int> saida)
        {
            HashSet<int> retiradas = mapa.Retiradas;
            List<int> rodada = mapa.Rodada;
            retiradas.Clear();
            if (!semFundacao) retiradas.Add(id);
            var apoio = new ConsultaApoio(mapa, retiradas, semFundacao, x, z);
            do
            {
                rodada.Clear();
                for (int i = 0; i < mapa.Dados.pecas.Count; i++)
                {
                    PecaConstruida p = mapa.Dados.pecas[i];
                    if (!mapa.Ativa(p) || retiradas.Contains(p.id)) continue;
                    LugarPeca lugar = Lugar(p);
                    if (!Suportada(apoio, lugar)) rodada.Add(p.id);
                }
                for (int i = 0; i < rodada.Count; i++)
                    if (retiradas.Add(rodada[i])) saida.Add(rodada[i]);
            } while (rodada.Count != 0);
            retiradas.Clear();
        }
    }
}

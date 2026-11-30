using System;
using System.Collections.Generic;
using UnityEngine;

namespace Jogo.Core
{
    /// <summary>Espaço no piso: um círculo (barril, banquinho) ou um retângulo que gira junto (estante, mesa).</summary>
    public readonly struct MedidaDecoracao
    {
        /// <summary>Círculo: o raio. Retângulo: metade da diagonal, o maior alcance em qualquer giro.</summary>
        public readonly float raio;
        public readonly float altura;
        /// <summary>Metade da largura (X) e do fundo (Z) antes do giro; 0 nos círculos.</summary>
        public readonly float meiaLargura, meioFundo;

        public bool Retangulo => meiaLargura > 0f && meioFundo > 0f;

        /// <summary>Círculo.</summary>
        public MedidaDecoracao(float raio, float altura)
        {
            this.raio = raio;
            this.altura = altura;
            meiaLargura = meioFundo = 0f;
        }

        /// <summary>Retângulo.</summary>
        public MedidaDecoracao(float meiaLargura, float meioFundo, float altura)
        {
            this.meiaLargura = meiaLargura;
            this.meioFundo = meioFundo;
            this.altura = altura;
            raio = Mathf.Sqrt(meiaLargura * meiaLargura + meioFundo * meioFundo);
        }
    }

    /// <summary>
    /// Regras puras da decoração livre sobre pisos da jangada (V1-02).
    /// Não altera o mapa nem os dados e não aloca memória nas consultas por quadro.
    /// </summary>
    public static class LogicaDecoracao
    {
        public const float Passo = 0.25f, PassoGiro = 15f;
        public const int Maximo = 80;

        private const float Celula = MedidasJangada.Celula;
        private const float Andar = MedidasJangada.AlturaAndar;
        private const float Folga = 0.01f;
        private const float Epsilon = 0.0001f;
        private const float MeiaEspessuraParede = 0.06f;
        private const float RaioPilar = 0.12f;
        private const float EspessuraTeto = 0.2f;
        private const float PassagemPorta = 0.6f;
        private const float MeiaLarguraVaoPorta = 0.45f;
        private const float RaioPadrao = 0.3f;
        private const float AlturaPadrao = 0.5f;
        private const float LimiteCoordenada = 1e6f;
        private const int PassosVolta = 24;

        public static float Encaixar(float valor)
        {
            if (!Valido(valor)) return 0f;
            float resultado = Mathf.Round(valor / Passo) * Passo;
            return resultado == 0f ? 0f : resultado;
        }

        public static float Giro(int passos)
        {
            int p = passos % PassosVolta;
            if (p < 0) p += PassosVolta;
            return p * PassoGiro;
        }

        public static MotivoConstrucao Validar(MapaConstrucao mapa, Func<string, MedidaDecoracao> medidas,
            string tipo, float x, int andar, float z) => Validar(mapa, medidas, tipo, x, andar, z, 0f);

        public static MotivoConstrucao Validar(MapaConstrucao mapa, Func<string, MedidaDecoracao> medidas,
            string tipo, float x, int andar, float z, float giro)
        {
            if (mapa == null || mapa.Dados == null || string.IsNullOrEmpty(tipo) || !Valido(giro) ||
                andar < 0 || andar >= MedidasJangada.MaximoAndares || !Valido(x) || !Valido(z))
                return MotivoConstrucao.ForaDoLimite;

            MedidaDecoracao medida = medidas != null ? medidas(tipo) : new MedidaDecoracao(RaioPadrao, AlturaPadrao);
            if (!Valido(medida.raio) || !Valido(medida.altura) || medida.raio < 0f || medida.altura < 0f)
                return MotivoConstrucao.ForaDoLimite;

            List<DecoracaoLivre> lista = mapa.Dados.decoracoes;
            if (ContarDecoracoes(lista) >= Maximo) return MotivoConstrucao.ForaDoLimite;

            var forma = new Forma(x, z, giro, medida, Folga);
            if (!TemPisoEmTodasCelulas(mapa, forma, andar)) return MotivoConstrucao.SemPiso;

            if (TocaCelulaOcupada(mapa, forma, andar) || SobrepoeDecoracao(lista, medidas, forma, andar))
                return MotivoConstrucao.Ocupado;

            if (AtravessaObstaculo(mapa, forma, andar)) return MotivoConstrucao.SemEspaco;

            float baseY = andar * Andar;
            if (LogicaConstrucao3D.TetoEm(mapa, new Vector3(x, baseY, z), out float teto) &&
                baseY + medida.altura > teto + Epsilon)
                return MotivoConstrucao.SemEspaco;

            return MotivoConstrucao.Pode;
        }

        public static bool Mirar(MapaConstrucao mapa, Vector3 origem, Vector3 direcao, float alcance,
            out float x, out int andar, out float z)
        {
            x = 0f;
            andar = 0;
            z = 0f;
            if (mapa == null || mapa.Dados == null || !mapa.TemLimites ||
                !Valido(origem) || !Valido(direcao) || !Valido(alcance) || alcance <= 0f)
                return false;

            float sqr = direcao.sqrMagnitude;
            if (!Valido(sqr) || sqr < Epsilon * Epsilon) return false;
            Vector3 dir = direcao / Mathf.Sqrt(sqr);
            if (dir.y >= -Epsilon) return false;

            float limite = LimiteAntesDeParede(mapa, origem, dir, alcance, out bool temParede);
            if (temParede) limite -= Epsilon;
            if (limite < 0f) return false;

            for (int a = MedidasJangada.MaximoAndares - 1; a >= 0; a--)
            {
                float t = (a * Andar - origem.y) / dir.y;
                if (t < 0f || t > limite) continue;
                float px = origem.x + dir.x * t;
                float pz = origem.z + dir.z * t;
                if (!DentroFaixaCelula(px, mapa.MinX, mapa.MaxX) || !DentroFaixaCelula(pz, mapa.MinZ, mapa.MaxZ))
                    continue;
                int gx = Mathf.FloorToInt(px / Celula);
                int gz = Mathf.FloorToInt(pz / Celula);
                if (!mapa.TemPiso(gx, a, gz)) continue;
                x = Encaixar(px);
                andar = a;
                z = Encaixar(pz);
                return true;
            }
            return false;
        }

        public static bool MirarExistente(MapaConstrucao mapa, Func<string, MedidaDecoracao> medidas,
            Vector3 origem, Vector3 direcao, float alcance, out int id, out float distancia)
        {
            id = 0;
            distancia = 0f;
            if (mapa == null || mapa.Dados == null || !Valido(origem) || !Valido(direcao) ||
                !Valido(alcance) || alcance <= 0f)
                return false;

            List<DecoracaoLivre> lista = mapa.Dados.decoracoes;
            if (lista == null || lista.Count == 0) return false;

            float sqr = direcao.sqrMagnitude;
            if (!Valido(sqr) || sqr < Epsilon * Epsilon) return false;
            Vector3 dir = direcao / Mathf.Sqrt(sqr);

            float limite = LimiteAntesDeParede(mapa, origem, dir, alcance, out bool temParede);
            if (temParede) limite -= Epsilon;
            if (limite < 0f) return false;

            float melhor = limite;
            bool achou = false;
            for (int i = 0; i < lista.Count; i++)
            {
                DecoracaoLivre d = lista[i];
                if (d == null || d.andar < 0 || d.andar >= MedidasJangada.MaximoAndares ||
                    !Valido(d.x) || !Valido(d.z)) continue;
                MedidaDecoracao m = MedidaSegura(medidas, d.tipo);
                float baseY = d.andar * Andar;
                if (!(m.Retangulo ? AcertaCaixa(origem, dir, melhor, new Forma(d.x, d.z, d.giro, m, 0f), baseY, baseY + m.altura, out float t)
                    : AcertaCilindro(origem, dir, melhor, d.x, d.z, m.raio, baseY, baseY + m.altura, out t)))
                    continue;
                if (achou && t >= melhor) continue;
                melhor = t;
                id = d.id;
                achou = true;
            }
            if (!achou) return false;
            distancia = melhor;
            return true;
        }

        public static bool OcupaCelula(MapaConstrucao mapa, Func<string, MedidaDecoracao> medidas,
            int x, int andar, int z)
        {
            if (mapa == null || mapa.Dados == null || andar < 0 || andar >= MedidasJangada.MaximoAndares)
                return false;
            List<DecoracaoLivre> lista = mapa.Dados.decoracoes;
            if (lista == null) return false;
            for (int i = 0; i < lista.Count; i++)
            {
                DecoracaoLivre d = lista[i];
                if (d == null || d.andar != andar || !Valido(d.x) || !Valido(d.z)) continue;
                MedidaDecoracao m = MedidaSegura(medidas, d.tipo);
                if (TocaCelula(FormaDe(d, m), x, z)) return true;
            }
            return false;
        }

        public static bool ConflitaComPeca(MapaConstrucao mapa, Func<string, MedidaDecoracao> medidas,
            in LugarPeca lugar)
        {
            if (mapa == null || mapa.Dados == null || string.IsNullOrEmpty(lugar.tipo)) return false;
            List<DecoracaoLivre> lista = mapa.Dados.decoracoes;
            if (lista == null || lista.Count == 0) return false;

            string tipo = lugar.tipo;
            if (TiposPeca.EhBorda(tipo))
            {
                if (lugar.lado < 0 || lugar.lado > 1) return false;
                bool porta = tipo == TiposPeca.Porta;
                for (int i = 0; i < lista.Count; i++)
                {
                    DecoracaoLivre d = lista[i];
                    if (d == null || d.andar != lugar.andar || !Valido(d.x) || !Valido(d.z)) continue;
                    MedidaDecoracao m = MedidaSegura(medidas, d.tipo);
                    if (AtravessaBorda(FormaDe(d, m), lugar.x, lugar.z, lugar.lado) ||
                        porta && AtravessaPassagemPorta(FormaDe(d, m), lugar.x, lugar.z, lugar.lado))
                        return true;
                }
                return false;
            }

            if (tipo == TiposPeca.Pilar)
            {
                if (lugar.lado < 0 || lugar.lado > 2) return false;
                PosicaoPilar(lugar.x, lugar.z, lugar.lado, out float px, out float pz);
                for (int i = 0; i < lista.Count; i++)
                {
                    DecoracaoLivre d = lista[i];
                    if (d == null || d.andar != lugar.andar || !Valido(d.x) || !Valido(d.z)) continue;
                    MedidaDecoracao m = MedidaSegura(medidas, d.tipo);
                    if (TocaCirculo(FormaDe(d, m), px, pz, RaioPilar)) return true;
                }
                return false;
            }

            if (tipo == TiposPeca.Escada || tipo == TiposPeca.EscadaMao)
            {
                DirecaoGiro(lugar.giro, out int dx, out int dz);
                int destinoX = lugar.x + dx, destinoZ = lugar.z + dz;
                for (int i = 0; i < lista.Count; i++)
                {
                    DecoracaoLivre d = lista[i];
                    if (d == null || !Valido(d.x) || !Valido(d.z)) continue;
                    if (d.andar != lugar.andar && d.andar != lugar.andar + 1) continue;
                    MedidaDecoracao m = MedidaSegura(medidas, d.tipo);
                    if (TocaCelula(FormaDe(d, m), lugar.x, lugar.z)) return true;
                    if (d.andar == lugar.andar + 1 && TocaCelula(FormaDe(d, m), destinoX, destinoZ))
                        return true;
                }
                return false;
            }

            if (tipo == TiposPeca.Piso || tipo == TiposPeca.Telhado || tipo == TiposPeca.TelhadoInclinado)
            {
                bool inclinado = tipo == TiposPeca.TelhadoInclinado;
                DirecaoGiro(lugar.giro, out int dx, out int dz);
                for (int i = 0; i < lista.Count; i++)
                {
                    DecoracaoLivre d = lista[i];
                    if (d == null || d.andar < 0 || d.andar >= lugar.andar || !Valido(d.x) || !Valido(d.z))
                        continue;
                    MedidaDecoracao m = MedidaSegura(medidas, d.tipo);
                    if (!TocaCelula(FormaDe(d, m), lugar.x, lugar.z)) continue;
                    float tetoNovo = lugar.andar * Andar - EspessuraTeto;
                    if (inclinado)
                    {
                        float avanco = ((d.x - (lugar.x + 0.5f) * Celula) * dx +
                            (d.z - (lugar.z + 0.5f) * Celula) * dz) / Celula + 0.5f;
                        tetoNovo += Mathf.Clamp01(avanco) * (Andar * 0.5f);
                    }
                    if (d.andar * Andar + m.altura > tetoNovo + Epsilon) return true;
                }
            }
            return false;
        }

        public static void SemApoio(MapaConstrucao mapa, Func<string, MedidaDecoracao> medidas, List<int> saida)
        {
            if (saida == null) return;
            saida.Clear();
            if (mapa == null || mapa.Dados == null) return;
            List<DecoracaoLivre> lista = mapa.Dados.decoracoes;
            if (lista == null) return;
            for (int i = 0; i < lista.Count; i++)
            {
                DecoracaoLivre d = lista[i];
                if (d == null) continue;
                if (d.andar < 0 || d.andar >= MedidasJangada.MaximoAndares || !Valido(d.x) || !Valido(d.z))
                {
                    saida.Add(d.id);
                    continue;
                }
                MedidaDecoracao m = MedidaSegura(medidas, d.tipo);
                if (!TemPisoEmTodasCelulas(mapa, FormaDe(d, m), d.andar)) saida.Add(d.id);
            }
        }

        private static bool Valido(float v) => !float.IsNaN(v) && !float.IsInfinity(v);
        private static bool Valido(Vector3 v) => Valido(v.x) && Valido(v.y) && Valido(v.z);

        private static MedidaDecoracao MedidaSegura(Func<string, MedidaDecoracao> medidas, string tipo)
        {
            if (medidas == null || string.IsNullOrEmpty(tipo))
                return new MedidaDecoracao(RaioPadrao, AlturaPadrao);
            MedidaDecoracao m = medidas(tipo);
            float h = Valido(m.altura) && m.altura > 0f ? m.altura : AlturaPadrao;
            if (m.Retangulo && Valido(m.raio)) return new MedidaDecoracao(m.meiaLargura, m.meioFundo, h);
            return new MedidaDecoracao(Valido(m.raio) && m.raio > 0f ? m.raio : RaioPadrao, h);
        }

        private static int ContarDecoracoes(List<DecoracaoLivre> lista)
        {
            if (lista == null) return 0;
            int total = 0;
            for (int i = 0; i < lista.Count; i++)
                if (lista[i] != null) total++;
            return total;
        }

        private static bool CoordenadaSegura(float x, float z, float raio) =>
            Mathf.Abs(x) <= LimiteCoordenada && Mathf.Abs(z) <= LimiteCoordenada && raio <= LimiteCoordenada;

        private static bool DentroFaixaCelula(float valor, int minCelula, int maxCelula)
        {
            float c = valor / Celula;
            return c >= minCelula && c < maxCelula + 1;
        }

        private static int ClampeCelula(float valor, int minimo, int maximo)
        {
            float c = valor / Celula;
            if (c <= minimo) return minimo;
            if (c >= maximo) return maximo;
            return Mathf.FloorToInt(c);
        }

        private static void DirecaoGiro(int giro, out int dx, out int dz)
        {
            dx = giro == 1 ? 1 : giro == 3 ? -1 : 0;
            dz = giro == 0 ? 1 : giro == 2 ? -1 : 0;
        }

        private static void PosicaoPilar(int gx, int gz, int lado, out float x, out float z)
        {
            x = (gx + (lado == 0 ? 0.5f : 1f)) * Celula;
            z = (gz + (lado == 1 ? 0.5f : 1f)) * Celula;
        }

        private static bool CirculoTocaCelula(float x, float z, float raio, int gx, int gz)
        {
            float x0 = gx * Celula, x1 = x0 + Celula;
            float z0 = gz * Celula, z1 = z0 + Celula;
            if (raio <= Folga)
                return x >= x0 && x < x1 && z >= z0 && z < z1;
            float efetivo = raio - Folga;
            float dx = x < x0 ? x0 - x : x > x1 ? x - x1 : 0f;
            float dz = z < z0 ? z0 - z : z > z1 ? z - z1 : 0f;
            return dx * dx + dz * dz < efetivo * efetivo;
        }

        /// <summary>A base no piso, já girada. Nos retângulos, a folga é tirada aqui, uma vez só.</summary>
        private readonly struct Forma
        {
            public readonly float x, z, raio, meiaX, meiaZ, cos, sen;
            public readonly bool retangulo;

            public Forma(float x, float z, float giro, in MedidaDecoracao medida, float folga)
            {
                this.x = x;
                this.z = z;
                raio = medida.raio;
                retangulo = medida.Retangulo;
                meiaX = retangulo ? Mathf.Max(Epsilon, medida.meiaLargura - folga) : 0f;
                meiaZ = retangulo ? Mathf.Max(Epsilon, medida.meioFundo - folga) : 0f;
                float radianos = retangulo && Valido(giro) ? giro * Mathf.Deg2Rad : 0f;
                cos = Mathf.Cos(radianos);
                sen = Mathf.Sin(radianos);
            }
        }

        private static Forma FormaDe(DecoracaoLivre d, in MedidaDecoracao medida) => new Forma(d.x, d.z, d.giro, medida, Folga);

        // Girado como no Unity (em volta de Y): a largura aponta para (cos, -sen) e o fundo para (sen, cos), em (x, z).
        // Dois retângulos não se tocam se algum dos eixos deles separa os dois (eixos separadores).
        private static bool TocaRetangulo(in Forma f, float minX, float maxX, float minZ, float maxZ)
        {
            if (!f.retangulo) return CirculoAtravessaRetangulo(f.x, f.z, f.raio, minX, maxX, minZ, maxZ);
            float cx = (minX + maxX) * 0.5f - f.x, cz = (minZ + maxZ) * 0.5f - f.z;
            float hx = (maxX - minX) * 0.5f, hz = (maxZ - minZ) * 0.5f;
            float c = Mathf.Abs(f.cos), s = Mathf.Abs(f.sen);
            return Mathf.Abs(cx) < hx + f.meiaX * c + f.meiaZ * s &&
                   Mathf.Abs(cz) < hz + f.meiaX * s + f.meiaZ * c &&
                   Mathf.Abs(cx * f.cos - cz * f.sen) < f.meiaX + hx * c + hz * s &&
                   Mathf.Abs(cx * f.sen + cz * f.cos) < f.meiaZ + hx * s + hz * c;
        }

        private static bool TocaCelula(in Forma f, int gx, int gz) => f.retangulo
            ? TocaRetangulo(f, gx * Celula, (gx + 1) * Celula, gz * Celula, (gz + 1) * Celula)
            : CirculoTocaCelula(f.x, f.z, f.raio, gx, gz);

        private static bool TocaCirculo(in Forma f, float cx, float cz, float raio)
        {
            float dx = cx - f.x, dz = cz - f.z;
            if (!f.retangulo)
            {
                float limite = f.raio + raio - Folga;
                return limite <= 0f ? dx * dx + dz * dz < Epsilon * Epsilon : dx * dx + dz * dz < limite * limite;
            }
            if (raio <= 0f) return false;
            float lx = Mathf.Max(0f, Mathf.Abs(dx * f.cos - dz * f.sen) - f.meiaX);
            float lz = Mathf.Max(0f, Mathf.Abs(dx * f.sen + dz * f.cos) - f.meiaZ);
            return lx * lx + lz * lz < raio * raio;
        }

        /// <summary><paramref name="a"/> vem com a folga e <paramref name="b"/> sem ela: encostar pode.</summary>
        private static bool TocaForma(in Forma a, in Forma b)
        {
            if (!b.retangulo) return TocaCirculo(a, b.x, b.z, b.raio);
            if (!a.retangulo) return TocaCirculo(b, a.x, a.z, a.raio - Folga);
            float dx = b.x - a.x, dz = b.z - a.z;
            return !Separa(a, b, dx, dz, a.cos, -a.sen) && !Separa(a, b, dx, dz, a.sen, a.cos) &&
                   !Separa(a, b, dx, dz, b.cos, -b.sen) && !Separa(a, b, dx, dz, b.sen, b.cos);
        }

        private static bool Separa(in Forma a, in Forma b, float dx, float dz, float ex, float ez) =>
            Mathf.Abs(dx * ex + dz * ez) >= Projecao(a, ex, ez) + Projecao(b, ex, ez);

        private static float Projecao(in Forma f, float ex, float ez) =>
            f.meiaX * Mathf.Abs(ex * f.cos - ez * f.sen) + f.meiaZ * Mathf.Abs(ex * f.sen + ez * f.cos);

        private static bool AcertaCaixa(Vector3 origem, Vector3 dir, float limite, in Forma f, float yMin, float yMax, out float distancia)
        {
            float dx = origem.x - f.x, dz = origem.z - f.z;
            float entrada = 0f, saida = limite;
            bool acertou = Recortar(origem.y, dir.y, yMin, yMax, ref entrada, ref saida) &&
                Recortar(dx * f.cos - dz * f.sen, dir.x * f.cos - dir.z * f.sen, -f.meiaX, f.meiaX, ref entrada, ref saida) &&
                Recortar(dx * f.sen + dz * f.cos, dir.x * f.sen + dir.z * f.cos, -f.meiaZ, f.meiaZ, ref entrada, ref saida);
            distancia = acertou ? entrada : 0f;
            return acertou;
        }

        private static bool TemPisoEmTodasCelulas(MapaConstrucao mapa, in Forma f, int andar)
        {
            float x = f.x, z = f.z, raio = f.raio;
            if (!mapa.TemLimites || !CoordenadaSegura(x, z, raio)) return false;
            int minX = Mathf.FloorToInt((x - raio) / Celula);
            int maxX = Mathf.FloorToInt((x + raio) / Celula);
            int minZ = Mathf.FloorToInt((z - raio) / Celula);
            int maxZ = Mathf.FloorToInt((z + raio) / Celula);
            for (int gx = minX; gx <= maxX; gx++)
                for (int gz = minZ; gz <= maxZ; gz++)
                    if (TocaCelula(f, gx, gz) && !mapa.TemPiso(gx, andar, gz))
                        return false;
            return true;
        }

        private static bool TocaCelulaOcupada(MapaConstrucao mapa, in Forma f, int andar)
        {
            float x = f.x, z = f.z, raio = f.raio;
            int minX = Mathf.FloorToInt((x - raio) / Celula);
            int maxX = Mathf.FloorToInt((x + raio) / Celula);
            int minZ = Mathf.FloorToInt((z - raio) / Celula);
            int maxZ = Mathf.FloorToInt((z + raio) / Celula);
            for (int gx = minX; gx <= maxX; gx++)
                for (int gz = minZ; gz <= maxZ; gz++)
                {
                    if (!TocaCelula(f, gx, gz)) continue;
                    if (mapa.TemEstacao(gx, andar, gz) || mapa.Escada(gx, andar, gz) != null ||
                        EscadaChegaEm(mapa, gx, andar, gz))
                        return true;
                }
            return false;
        }

        private static bool EscadaChegaEm(MapaConstrucao mapa, int gx, int andar, int gz)
        {
            if (andar <= 0) return false;
            int abaixo = andar - 1;
            if (mapa.Escada(gx, abaixo, gz) != null) return true;
            PecaConstruida p = mapa.Escada(gx, abaixo, gz - 1);
            if (p != null && p.giro == 0) return true;
            p = mapa.Escada(gx - 1, abaixo, gz);
            if (p != null && p.giro == 1) return true;
            p = mapa.Escada(gx, abaixo, gz + 1);
            if (p != null && p.giro == 2) return true;
            p = mapa.Escada(gx + 1, abaixo, gz);
            return p != null && p.giro == 3;
        }

        private static bool SobrepoeDecoracao(List<DecoracaoLivre> lista, Func<string, MedidaDecoracao> medidas,
            in Forma f, int andar)
        {
            if (lista == null) return false;
            for (int i = 0; i < lista.Count; i++)
            {
                DecoracaoLivre d = lista[i];
                if (d == null || d.andar != andar || !Valido(d.x) || !Valido(d.z)) continue;
                MedidaDecoracao m = MedidaSegura(medidas, d.tipo);
                if (TocaForma(f, new Forma(d.x, d.z, d.giro, m, 0f))) return true;
            }
            return false;
        }

        private static bool AtravessaObstaculo(MapaConstrucao mapa, in Forma f, int andar)
        {
            float x = f.x, z = f.z, raio = f.raio;
            float margem = raio + PassagemPorta;
            int minX = Mathf.FloorToInt((x - margem) / Celula) - 1;
            int maxX = Mathf.FloorToInt((x + margem) / Celula);
            int minZ = Mathf.FloorToInt((z - margem) / Celula) - 1;
            int maxZ = Mathf.FloorToInt((z + margem) / Celula);
            for (int gx = minX; gx <= maxX; gx++)
                for (int gz = minZ; gz <= maxZ; gz++)
                {
                    for (int lado = 0; lado < 2; lado++)
                    {
                        PecaConstruida borda = mapa.Borda(gx, andar, gz, lado);
                        if (borda == null) continue;
                        if (AtravessaBorda(f, gx, gz, lado)) return true;
                        if (borda.tipo == TiposPeca.Porta && AtravessaPassagemPorta(f, gx, gz, lado))
                            return true;
                    }
                    for (int lado = 0; lado < 3; lado++)
                    {
                        if (mapa.Pilar(gx, andar, gz, lado) == null) continue;
                        PosicaoPilar(gx, gz, lado, out float px, out float pz);
                        if (TocaCirculo(f, px, pz, RaioPilar)) return true;
                    }
                }
            return false;
        }

        private static bool CirculoAtravessaRetangulo(float x, float z, float raio,
            float minX, float maxX, float minZ, float maxZ)
        {
            float dx = x < minX ? minX - x : x > maxX ? x - maxX : 0f;
            float dz = z < minZ ? minZ - z : z > maxZ ? z - maxZ : 0f;
            if (dx == 0f && dz == 0f) return true;
            float efetivo = raio - Folga;
            return efetivo > 0f && dx * dx + dz * dz < efetivo * efetivo;
        }

        private static bool AtravessaBorda(in Forma f, int gx, int gz, int lado)
        {
            if (lado == 0)
            {
                float zBorda = (gz + 1f) * Celula;
                return TocaRetangulo(f,
                    gx * Celula, (gx + 1f) * Celula,
                    zBorda - MeiaEspessuraParede, zBorda + MeiaEspessuraParede);
            }
            float xBorda = (gx + 1f) * Celula;
            return TocaRetangulo(f,
                xBorda - MeiaEspessuraParede, xBorda + MeiaEspessuraParede,
                gz * Celula, (gz + 1f) * Celula);
        }

        private static bool AtravessaPassagemPorta(in Forma f, int gx, int gz, int lado)
        {
            if (lado == 0)
            {
                float cx = (gx + 0.5f) * Celula;
                float zPorta = (gz + 1f) * Celula;
                return TocaRetangulo(f,
                    cx - MeiaLarguraVaoPorta, cx + MeiaLarguraVaoPorta,
                    zPorta - PassagemPorta, zPorta + PassagemPorta);
            }
            float xPorta = (gx + 1f) * Celula;
            float cz = (gz + 0.5f) * Celula;
            return TocaRetangulo(f,
                xPorta - PassagemPorta, xPorta + PassagemPorta,
                cz - MeiaLarguraVaoPorta, cz + MeiaLarguraVaoPorta);
        }

        private static int ClampeAndar(float y)
        {
            float a = y / Andar;
            if (a <= 0f) return 0;
            if (a >= MedidasJangada.MaximoAndares - 1) return MedidasJangada.MaximoAndares - 1;
            return Mathf.FloorToInt(a);
        }

        private static float LimiteAntesDeParede(MapaConstrucao mapa, Vector3 origem, Vector3 dir,
            float alcance, out bool temParede)
        {
            temParede = false;
            if (!mapa.TemLimites) return alcance;
            Vector3 fim = origem + dir * alcance;
            float segMinX = Mathf.Min(origem.x, fim.x), segMaxX = Mathf.Max(origem.x, fim.x);
            float segMinZ = Mathf.Min(origem.z, fim.z), segMaxZ = Mathf.Max(origem.z, fim.z);
            float segMinY = Mathf.Min(origem.y, fim.y), segMaxY = Mathf.Max(origem.y, fim.y);
            if (segMaxX < mapa.MinX * Celula - MeiaEspessuraParede ||
                segMinX > (mapa.MaxX + 1) * Celula + MeiaEspessuraParede ||
                segMaxZ < mapa.MinZ * Celula - MeiaEspessuraParede ||
                segMinZ > (mapa.MaxZ + 1) * Celula + MeiaEspessuraParede ||
                segMaxY < 0f || segMinY > MedidasJangada.MaximoAndares * Andar)
                return alcance;

            int minX = ClampeCelula(segMinX - MeiaEspessuraParede, mapa.MinX - 1, mapa.MaxX + 1) - 1;
            if (minX < mapa.MinX - 1) minX = mapa.MinX - 1;
            int maxX = ClampeCelula(segMaxX + MeiaEspessuraParede, mapa.MinX - 1, mapa.MaxX + 1);
            int minZ = ClampeCelula(segMinZ - MeiaEspessuraParede, mapa.MinZ - 1, mapa.MaxZ + 1) - 1;
            if (minZ < mapa.MinZ - 1) minZ = mapa.MinZ - 1;
            int maxZ = ClampeCelula(segMaxZ + MeiaEspessuraParede, mapa.MinZ - 1, mapa.MaxZ + 1);
            int minA = ClampeAndar(segMinY);
            int maxA = ClampeAndar(segMaxY);

            float melhor = alcance;
            for (int gx = minX; gx <= maxX; gx++)
                for (int gz = minZ; gz <= maxZ; gz++)
                    for (int a = minA; a <= maxA; a++)
                        for (int lado = 0; lado < 2; lado++)
                        {
                            PecaConstruida p = mapa.Borda(gx, a, gz, lado);
                            if (p == null || p.tipo == TiposPeca.Porta && p.aberta) continue;
                            float h = p.tipo == TiposPeca.MeiaParede ? 1.2f : p.tipo == TiposPeca.Cerca ? 0.85f : Andar;
                            float baseY = a * Andar;
                            float bMinX, bMaxX, bMinZ, bMaxZ;
                            if (lado == 0)
                            {
                                float zBorda = (gz + 1f) * Celula;
                                bMinX = gx * Celula;
                                bMaxX = (gx + 1f) * Celula;
                                bMinZ = zBorda - MeiaEspessuraParede;
                                bMaxZ = zBorda + MeiaEspessuraParede;
                            }
                            else
                            {
                                float xBorda = (gx + 1f) * Celula;
                                bMinX = xBorda - MeiaEspessuraParede;
                                bMaxX = xBorda + MeiaEspessuraParede;
                                bMinZ = gz * Celula;
                                bMaxZ = (gz + 1f) * Celula;
                            }
                            float entrada = 0f, saida = melhor;
                            if (Recortar(origem.x, dir.x, bMinX, bMaxX, ref entrada, ref saida) &&
                                Recortar(origem.y, dir.y, baseY, baseY + h, ref entrada, ref saida) &&
                                Recortar(origem.z, dir.z, bMinZ, bMaxZ, ref entrada, ref saida) &&
                                (!temParede || entrada < melhor))
                            {
                                melhor = entrada;
                                temParede = true;
                            }
                        }
            return melhor;
        }

        private static bool AcertaCilindro(Vector3 origem, Vector3 dir, float limite,
            float cx, float cz, float raio, float yMin, float yMax, out float distancia)
        {
            distancia = 0f;
            float tMin = 0f, tMax = limite;
            if (!Recortar(origem.y, dir.y, yMin, yMax, ref tMin, ref tMax)) return false;

            float rx = origem.x - cx;
            float rz = origem.z - cz;
            float a = dir.x * dir.x + dir.z * dir.z;
            float c = rx * rx + rz * rz - raio * raio;

            if (a < Epsilon * Epsilon)
            {
                if (c > 0f) return false;
                distancia = tMin;
                return true;
            }

            float b = rx * dir.x + rz * dir.z;
            float disc = b * b - a * c;
            if (disc < 0f) return false;

            float raiz = Mathf.Sqrt(disc);
            float t0 = (-b - raiz) / a;
            float t1 = (-b + raiz) / a;
            if (t0 > tMin) tMin = t0;
            if (t1 < tMax) tMax = t1;
            if (tMin > tMax) return false;

            distancia = tMin;
            return true;
        }

        private static bool Recortar(float origem, float direcao, float minimo, float maximo,
            ref float entrada, ref float saida)
        {
            if (Mathf.Abs(direcao) < Epsilon) return origem >= minimo && origem <= maximo;
            float a = (minimo - origem) / direcao;
            float b = (maximo - origem) / direcao;
            if (a > b) { float troca = a; a = b; b = troca; }
            if (a > entrada) entrada = a;
            if (b < saida) saida = b;
            return entrada <= saida;
        }
    }
}

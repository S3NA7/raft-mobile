using System;
using System.Collections.Generic;
using UnityEngine;

namespace Jogo.Core
{
    public readonly struct MedidaDecoracao
    {
        public readonly float raio, altura;

        public MedidaDecoracao(float raio, float altura)
        {
            this.raio = raio;
            this.altura = altura;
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
            string tipo, float x, int andar, float z)
        {
            if (mapa == null || mapa.Dados == null || string.IsNullOrEmpty(tipo) ||
                andar < 0 || andar >= MedidasJangada.MaximoAndares || !Valido(x) || !Valido(z))
                return MotivoConstrucao.ForaDoLimite;

            MedidaDecoracao medida = medidas != null ? medidas(tipo) : new MedidaDecoracao(RaioPadrao, AlturaPadrao);
            if (!Valido(medida.raio) || !Valido(medida.altura) || medida.raio < 0f || medida.altura < 0f)
                return MotivoConstrucao.ForaDoLimite;

            List<DecoracaoLivre> lista = mapa.Dados.decoracoes;
            if (ContarDecoracoes(lista) >= Maximo) return MotivoConstrucao.ForaDoLimite;

            float raio = medida.raio;
            if (!TemPisoEmTodasCelulas(mapa, x, andar, z, raio)) return MotivoConstrucao.SemPiso;

            if (TocaCelulaOcupada(mapa, x, andar, z, raio) || SobrepoeDecoracao(lista, medidas, x, andar, z, raio))
                return MotivoConstrucao.Ocupado;

            if (AtravessaObstaculo(mapa, x, andar, z, raio)) return MotivoConstrucao.SemEspaco;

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
                if (!AcertaCilindro(origem, dir, melhor, d.x, d.z, m.raio, baseY, baseY + m.altura, out float t))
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
                if (CirculoTocaCelula(d.x, d.z, m.raio, x, z)) return true;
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
                    if (CirculoAtravessaBorda(d.x, d.z, m.raio, lugar.x, lugar.z, lugar.lado) ||
                        porta && CirculoAtravessaPassagemPorta(d.x, d.z, m.raio, lugar.x, lugar.z, lugar.lado))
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
                    if (CirculoAtravessaPilar(d.x, d.z, m.raio, px, pz)) return true;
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
                    if (CirculoTocaCelula(d.x, d.z, m.raio, lugar.x, lugar.z)) return true;
                    if (d.andar == lugar.andar + 1 && CirculoTocaCelula(d.x, d.z, m.raio, destinoX, destinoZ))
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
                    if (!CirculoTocaCelula(d.x, d.z, m.raio, lugar.x, lugar.z)) continue;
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
                if (!TemPisoEmTodasCelulas(mapa, d.x, d.andar, d.z, m.raio)) saida.Add(d.id);
            }
        }

        private static bool Valido(float v) => !float.IsNaN(v) && !float.IsInfinity(v);
        private static bool Valido(Vector3 v) => Valido(v.x) && Valido(v.y) && Valido(v.z);

        private static MedidaDecoracao MedidaSegura(Func<string, MedidaDecoracao> medidas, string tipo)
        {
            if (medidas == null || string.IsNullOrEmpty(tipo))
                return new MedidaDecoracao(RaioPadrao, AlturaPadrao);
            MedidaDecoracao m = medidas(tipo);
            float r = Valido(m.raio) && m.raio > 0f ? m.raio : RaioPadrao;
            float h = Valido(m.altura) && m.altura > 0f ? m.altura : AlturaPadrao;
            return new MedidaDecoracao(r, h);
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

        private static bool TemPisoEmTodasCelulas(MapaConstrucao mapa, float x, int andar, float z, float raio)
        {
            if (!mapa.TemLimites || !CoordenadaSegura(x, z, raio)) return false;
            int minX = Mathf.FloorToInt((x - raio) / Celula);
            int maxX = Mathf.FloorToInt((x + raio) / Celula);
            int minZ = Mathf.FloorToInt((z - raio) / Celula);
            int maxZ = Mathf.FloorToInt((z + raio) / Celula);
            for (int gx = minX; gx <= maxX; gx++)
                for (int gz = minZ; gz <= maxZ; gz++)
                    if (CirculoTocaCelula(x, z, raio, gx, gz) && !mapa.TemPiso(gx, andar, gz))
                        return false;
            return true;
        }

        private static bool TocaCelulaOcupada(MapaConstrucao mapa, float x, int andar, float z, float raio)
        {
            int minX = Mathf.FloorToInt((x - raio) / Celula);
            int maxX = Mathf.FloorToInt((x + raio) / Celula);
            int minZ = Mathf.FloorToInt((z - raio) / Celula);
            int maxZ = Mathf.FloorToInt((z + raio) / Celula);
            for (int gx = minX; gx <= maxX; gx++)
                for (int gz = minZ; gz <= maxZ; gz++)
                {
                    if (!CirculoTocaCelula(x, z, raio, gx, gz)) continue;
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
            float x, int andar, float z, float raio)
        {
            if (lista == null) return false;
            for (int i = 0; i < lista.Count; i++)
            {
                DecoracaoLivre d = lista[i];
                if (d == null || d.andar != andar || !Valido(d.x) || !Valido(d.z)) continue;
                MedidaDecoracao m = MedidaSegura(medidas, d.tipo);
                float limite = raio + m.raio - Folga;
                float dx = x - d.x, dz = z - d.z;
                float distSq = dx * dx + dz * dz;
                if (limite <= 0f ? distSq < Epsilon * Epsilon : distSq < limite * limite) return true;
            }
            return false;
        }

        private static bool AtravessaObstaculo(MapaConstrucao mapa, float x, int andar, float z, float raio)
        {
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
                        if (CirculoAtravessaBorda(x, z, raio, gx, gz, lado)) return true;
                        if (borda.tipo == TiposPeca.Porta && CirculoAtravessaPassagemPorta(x, z, raio, gx, gz, lado))
                            return true;
                    }
                    for (int lado = 0; lado < 3; lado++)
                    {
                        if (mapa.Pilar(gx, andar, gz, lado) == null) continue;
                        PosicaoPilar(gx, gz, lado, out float px, out float pz);
                        if (CirculoAtravessaPilar(x, z, raio, px, pz)) return true;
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

        private static bool CirculoAtravessaBorda(float x, float z, float raio, int gx, int gz, int lado)
        {
            if (lado == 0)
            {
                float zBorda = (gz + 1f) * Celula;
                return CirculoAtravessaRetangulo(x, z, raio,
                    gx * Celula, (gx + 1f) * Celula,
                    zBorda - MeiaEspessuraParede, zBorda + MeiaEspessuraParede);
            }
            float xBorda = (gx + 1f) * Celula;
            return CirculoAtravessaRetangulo(x, z, raio,
                xBorda - MeiaEspessuraParede, xBorda + MeiaEspessuraParede,
                gz * Celula, (gz + 1f) * Celula);
        }

        private static bool CirculoAtravessaPassagemPorta(float x, float z, float raio, int gx, int gz, int lado)
        {
            if (lado == 0)
            {
                float cx = (gx + 0.5f) * Celula;
                float zPorta = (gz + 1f) * Celula;
                return CirculoAtravessaRetangulo(x, z, raio,
                    cx - MeiaLarguraVaoPorta, cx + MeiaLarguraVaoPorta,
                    zPorta - PassagemPorta, zPorta + PassagemPorta);
            }
            float xPorta = (gx + 1f) * Celula;
            float cz = (gz + 0.5f) * Celula;
            return CirculoAtravessaRetangulo(x, z, raio,
                xPorta - PassagemPorta, xPorta + PassagemPorta,
                cz - MeiaLarguraVaoPorta, cz + MeiaLarguraVaoPorta);
        }

        private static bool CirculoAtravessaPilar(float x, float z, float raio, float px, float pz)
        {
            float limite = raio + RaioPilar - Folga;
            if (limite <= 0f) return false;
            float dx = x - px, dz = z - pz;
            return dx * dx + dz * dz < limite * limite;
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

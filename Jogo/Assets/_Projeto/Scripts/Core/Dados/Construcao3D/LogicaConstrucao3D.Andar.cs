using UnityEngine;

namespace Jogo.Core
{
    public static partial class LogicaConstrucao3D
    {
        private static float AlturaRampa(PecaConstruida p, Vector3 local, float subida)
        {
            Direcao(p.giro, out int dx, out int dz);
            float avanco = ((local.x - (p.x + 0.5f) * Celula) * dx + (local.z - (p.z + 0.5f) * Celula) * dz) / Celula + 0.5f;
            return p.andar * Andar + Mathf.Clamp01(avanco) * subida;
        }

        public static bool PisoEm(MapaConstrucao mapa, Vector3 local, float degrau, out float altura)
        {
            int x = Mathf.FloorToInt(local.x / Celula), z = Mathf.FloorToInt(local.z / Celula);
            bool achou = mapa.TemPiso(x, 0, z);
            altura = achou ? 0f : float.NegativeInfinity;
            float limite = local.y + Mathf.Max(0f, degrau) + Epsilon;
            for (int a = 1; a <= 3; a++)
            {
                PecaConstruida p = mapa.Superficie(x, a, z);
                if (p == null) continue;
                float h = p.tipo == TiposPeca.TelhadoInclinado ? AlturaRampa(p, local, Andar * 0.5f) : a * Andar;
                if (h <= limite && h > altura) { altura = h; achou = true; }
            }
            for (int a = 0; a < 2; a++)
            {
                PecaConstruida p = mapa.Escada(x, a, z);
                if (p == null || p.tipo != TiposPeca.Escada) continue;
                float h = AlturaRampa(p, local, Andar);
                if (h <= limite && h > altura) { altura = h; achou = true; }
            }
            if (!achou) altura = 0f;
            return achou;
        }

        public static bool TetoEm(MapaConstrucao mapa, Vector3 local, out float altura)
        {
            int x = Mathf.FloorToInt(local.x / Celula), z = Mathf.FloorToInt(local.z / Celula);
            altura = float.PositiveInfinity;
            for (int a = 1; a <= 3; a++)
            {
                PecaConstruida p = mapa.Superficie(x, a, z);
                if (p == null) continue;
                float h = (p.tipo == TiposPeca.TelhadoInclinado ? AlturaRampa(p, local, Andar * 0.5f) : a * Andar) - 0.2f;
                if (h >= local.y - Epsilon && h < altura) altura = h;
            }
            for (int a = 0; a < 2; a++)
            {
                PecaConstruida p = mapa.Escada(x, a, z);
                if (p == null || p.tipo != TiposPeca.Escada) continue;
                float h = AlturaRampa(p, local, Andar) - 0.2f;
                if (h >= local.y - Epsilon && h < altura) altura = h;
            }
            if (!float.IsPositiveInfinity(altura)) return true;
            altura = 0f;
            return false;
        }

        public static bool EscadaDeMaoEm(MapaConstrucao mapa, Vector3 local, out PecaConstruida escada, out Vector3 direcao)
        {
            escada = null;
            direcao = Vector3.zero;
            int x = Mathf.FloorToInt(local.x / Celula), z = Mathf.FloorToInt(local.z / Celula);
            float melhor = float.PositiveInfinity;
            // Inclui o vizinho: permite agarrar a escada ao descer pelo desembarque.
            for (int cx = x - 1; cx <= x + 1; cx++)
                for (int cz = z - 1; cz <= z + 1; cz++)
                    for (int a = 0; a < 2; a++)
                    {
                        PecaConstruida p = mapa.Escada(cx, a, cz);
                        if (p == null || p.tipo != TiposPeca.EscadaMao || local.y < a * Andar - 0.45f || local.y > (a + 1) * Andar + 0.1f) continue;
                        LugarPeca lugar = Lugar(p);
                        Ponto(lugar, out Vector3 centro, out _);
                        Direcao(p.giro, out int dx, out int dz);
                        float frente = (local.x - centro.x) * dx + (local.z - centro.z) * dz;
                        float lado = (local.x - centro.x) * dz - (local.z - centro.z) * dx;
                        if (Mathf.Abs(frente) > 0.35f + Epsilon || Mathf.Abs(lado) > 0.35f + Epsilon) continue;
                        float d = frente * frente + lado * lado;
                        if (d >= melhor) continue;
                        melhor = d;
                        escada = p;
                        direcao = new Vector3(dx, 0f, dz);
                    }
            return escada != null;
        }

        public static bool Bloqueia(MapaConstrucao mapa, Vector3 local, Vector3 passo, float raioCorpo)
        {
            if (passo.x * passo.x + passo.z * passo.z < Epsilon * Epsilon) return false;
            raioCorpo = Mathf.Max(0f, raioCorpo);
            Vector3 fim = local + passo;
            int minX = Mathf.FloorToInt((Mathf.Min(local.x, fim.x) - raioCorpo - 0.12f) / Celula) - 1;
            int maxX = Mathf.FloorToInt((Mathf.Max(local.x, fim.x) + raioCorpo + 0.12f) / Celula);
            int minZ = Mathf.FloorToInt((Mathf.Min(local.z, fim.z) - raioCorpo - 0.12f) / Celula) - 1;
            int maxZ = Mathf.FloorToInt((Mathf.Max(local.z, fim.z) + raioCorpo + 0.12f) / Celula);
            for (int x = minX; x <= maxX; x++)
                for (int z = minZ; z <= maxZ; z++)
                    for (int a = 0; a < 3; a++)
                    {
                        for (int lado = 0; lado < 2; lado++)
                        {
                            PecaConstruida p = mapa.Borda(x, a, z, lado);
                            if (p == null || p.tipo == TiposPeca.Porta && p.aberta) continue;
                            float h = p.tipo == TiposPeca.MeiaParede ? 1.2f : p.tipo == TiposPeca.Cerca ? 0.85f : Andar;
                            if (!TrechoNaAltura(local, fim, a * Andar, a * Andar + h, out Vector3 inicio, out Vector3 destino)) continue;
                            float ax = (x + (lado == 1 ? 1f : 0f)) * Celula;
                            float az = (z + (lado == 0 ? 1f : 0f)) * Celula;
                            if (Cruza(inicio, destino, ax, az, ax + (lado == 0 ? Celula : 0f), az + (lado == 1 ? Celula : 0f), raioCorpo)) return true;
                        }
                        if (TrechoNaAltura(local, fim, a * Andar, (a + 1) * Andar, out Vector3 de, out Vector3 ate))
                            for (int lado = 0; lado < 3; lado++)
                            {
                                PecaConstruida p = mapa.Pilar(x, a, z, lado);
                                if (p == null) continue;
                                LugarPeca lugar = Lugar(p);
                                Ponto(lugar, out Vector3 centro, out _);
                                if (Cruza(de, ate, centro.x, centro.z, centro.x, centro.z, raioCorpo + 0.12f)) return true;
                            }
                        PecaConstruida rampa = mapa.Escada(x, a, z);
                        if (rampa != null && rampa.tipo == TiposPeca.Escada && BloqueiaRampa(rampa, local, fim, raioCorpo)) return true;
                    }
            return false;
        }

        private static bool TrechoNaAltura(Vector3 de, Vector3 ate, float baseY, float topo, out Vector3 inicio, out Vector3 fim)
        {
            float t0 = 0f, t1 = 1f;
            bool tem = Recortar(de.y, ate.y - de.y, baseY - Epsilon, topo - Epsilon, ref t0, ref t1);
            inicio = de + (ate - de) * t0;
            fim = de + (ate - de) * t1;
            return tem;
        }

        private static bool BloqueiaRampa(PecaConstruida p, Vector3 de, Vector3 ate, float raio)
        {
            if (!TrechoNaAltura(de, ate, p.andar * Andar, (p.andar + 1) * Andar - 0.45f, out de, out ate)) return false;
            Direcao(p.giro, out int dx, out int dz);
            float cx = (p.x + 0.5f) * Celula, cz = (p.z + 0.5f) * Celula;
            // Coordenadas da rampa: X lateral, Z no sentido da subida.
            Vector3 inicio = new Vector3((de.x - cx) * dz - (de.z - cz) * dx, de.y, (de.x - cx) * dx + (de.z - cz) * dz);
            Vector3 fim = new Vector3((ate.x - cx) * dz - (ate.z - cz) * dx, ate.y, (ate.x - cx) * dx + (ate.z - cz) * dz);
            float metade = Celula * 0.5f;
            float baixo = Mathf.Clamp01((Mathf.Min(de.y, ate.y) + 0.45f - p.andar * Andar) / Andar) * Celula - metade;
            // Quadro muito longo: não deixa o pé atravessar a rampa por baixo.
            // A plataforma pode subdividir esse movimento para continuar subindo.
            if (Mathf.Abs(inicio.x) < metade && Mathf.Abs(fim.x) < metade &&
                inicio.z < metade && fim.z >= -metade && fim.z > inicio.z)
            {
                float hInicio = p.andar * Andar + Mathf.Clamp01((inicio.z + metade) / Celula) * Andar;
                float hFim = p.andar * Andar + Mathf.Clamp01((fim.z + metade) / Celula) * Andar;
                if (hInicio <= de.y + 0.45f + Epsilon && hFim > ate.y + 0.45f + Epsilon) return true;
            }
            // Quem está sobre a rampa pode sair pelas bordas. O raio do corpo não
            // deve colidir com o espelho final durante a própria subida.
            return inicio.x <= -metade && Cruza(inicio, fim, -metade, baixo, -metade, metade, raio) ||
                inicio.x >= metade && Cruza(inicio, fim, metade, baixo, metade, metade, raio) ||
                inicio.z >= metade && Cruza(inicio, fim, -metade, metade, metade, metade, raio);
        }

        // Distância entre o trecho inteiro do movimento e uma borda (cápsula no plano XZ).
        private static bool Cruza(Vector3 de, Vector3 ate, float ax, float az, float bx, float bz, float raio)
        {
            float inicial = DistanciaPontoTrecho(de.x, de.z, ax, az, bx, bz);
            float final = DistanciaPontoTrecho(ate.x, ate.z, ax, az, bx, bz);
            float limite = raio * raio;
            // Dentro de um obstáculo antigo: permite se afastar, inclusive saindo pelo outro lado.
            if (inicial < limite - Epsilon && final >= inicial - Epsilon) return false;
            if (final < limite - Epsilon) return true;
            float dx = ate.x - de.x, dz = ate.z - de.z, ex = bx - ax, ez = bz - az;
            float cruz = dx * ez - dz * ex;
            if (Mathf.Abs(cruz) > Epsilon)
            {
                float t = ((ax - de.x) * ez - (az - de.z) * ex) / cruz;
                float u = ((ax - de.x) * dz - (az - de.z) * dx) / cruz;
                if (t >= 0f && t <= 1f && u >= 0f && u <= 1f) return true;
            }
            return Mathf.Min(inicial, Mathf.Min(DistanciaPontoTrecho(ax, az, de.x, de.z, ate.x, ate.z),
                DistanciaPontoTrecho(bx, bz, de.x, de.z, ate.x, ate.z))) < limite - Epsilon;
        }

        private static float DistanciaPontoTrecho(float x, float z, float ax, float az, float bx, float bz)
        {
            float dx = bx - ax, dz = bz - az, tamanho = dx * dx + dz * dz;
            float t = tamanho > Epsilon * Epsilon ? Mathf.Clamp01(((x - ax) * dx + (z - az) * dz) / tamanho) : 0f;
            float px = x - ax - t * dx, pz = z - az - t * dz;
            return px * px + pz * pz;
        }

        private static bool Recortar(float origem, float direcao, float minimo, float maximo, ref float entrada, ref float saida)
        {
            if (Mathf.Abs(direcao) < Epsilon) return origem >= minimo && origem <= maximo;
            float a = (minimo - origem) / direcao, b = (maximo - origem) / direcao;
            if (a > b) { float troca = a; a = b; b = troca; }
            entrada = Mathf.Max(entrada, a);
            saida = Mathf.Min(saida, b);
            return entrada <= saida;
        }
    }
}

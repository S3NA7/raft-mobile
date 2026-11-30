using UnityEngine;

namespace Jogo.Core
{
    public static partial class LogicaConstrucao3D
    {
        /// <summary>Procura centros de encaixe a até 1,1 m do trecho da mira; empates favorecem o mais próximo do jogador.</summary>
        public static bool Mirar(MapaConstrucao mapa, string tipo, int giro, Vector3 origemLocal, Vector3 direcaoLocal,
            float alcance, out LugarPeca lugar, out MotivoConstrucao motivo)
        {
            lugar = default;
            motivo = MotivoConstrucao.ForaDoLimite;
            if (alcance <= 0f || direcaoLocal.sqrMagnitude < Epsilon * Epsilon || !mapa.TemLimites) return false;
            Vector3 direcao = direcaoLocal.normalized;
            Vector3 fim = origemLocal + direcao * alcance;
            const float ima = 1.1f;
            int minX = Mathf.Max(mapa.MinX - 1, Mathf.FloorToInt((Mathf.Min(origemLocal.x, fim.x) - ima) / Celula) - 1);
            int maxX = Mathf.Min(mapa.MaxX + 1, Mathf.FloorToInt((Mathf.Max(origemLocal.x, fim.x) + ima) / Celula));
            int minZ = Mathf.Max(mapa.MinZ - 1, Mathf.FloorToInt((Mathf.Min(origemLocal.z, fim.z) - ima) / Celula) - 1);
            int maxZ = Mathf.Min(mapa.MaxZ + 1, Mathf.FloorToInt((Mathf.Max(origemLocal.z, fim.z) + ima) / Celula));
            int minimo = Superficie(tipo) ? 1 : 0;
            int maximo = tipo == "fundacao" ? 0 : Telhado(tipo) ? 3 : Escada(tipo) ? 1 : 2;
            int lados = tipo == TiposPeca.Pilar ? 3 : TiposPeca.EhBorda(tipo) ? 2 : 1;
            float distanciaValida = float.PositiveInfinity, distanciaInvalida = float.PositiveInfinity;
            float pertoValido = float.PositiveInfinity, pertoInvalido = float.PositiveInfinity;
            LugarPeca invalido = default;
            MotivoConstrucao erro = MotivoConstrucao.ForaDoLimite;
            bool achouValido = false, achouInvalido = false;
            for (int x = minX; x <= maxX; x++)
                for (int z = minZ; z <= maxZ; z++)
                    for (int a = minimo; a <= maximo; a++)
                        for (int lado = 0; lado < lados; lado++)
                        {
                            var candidato = new LugarPeca(tipo, x, a, z, lado, giro);
                            Ponto(candidato, out Vector3 ponto, out _);
                            if (tipo == TiposPeca.Pilar || Escada(tipo) || TiposPeca.EhParedeInteira(tipo)) ponto.y += Andar * 0.5f;
                            else if (tipo == TiposPeca.MeiaParede || tipo == TiposPeca.TelhadoInclinado) ponto.y += 0.6f;
                            else if (tipo == TiposPeca.Cerca) ponto.y += 0.425f;
                            float perto = Vector3.Dot(ponto - origemLocal, direcao);
                            if (perto < 0f || perto > alcance) continue;
                            float distancia = (ponto - origemLocal - direcao * perto).sqrMagnitude;
                            if (distancia > ima * ima || !Melhor(distancia, perto, distanciaValida, pertoValido)) continue;
                            MotivoConstrucao teste = tipo == "fundacao" ? ValidarFundacao(mapa, x, z) : Validar(mapa, candidato);
                            if (teste == MotivoConstrucao.Pode)
                            {
                                distanciaValida = distancia;
                                pertoValido = perto;
                                lugar = candidato;
                                achouValido = true;
                            }
                            else if (Melhor(distancia, perto, distanciaInvalida, pertoInvalido))
                            {
                                distanciaInvalida = distancia;
                                pertoInvalido = perto;
                                invalido = candidato;
                                erro = teste;
                                achouInvalido = true;
                            }
                        }
            if (achouValido) { motivo = MotivoConstrucao.Pode; return true; }
            if (achouInvalido) { lugar = invalido; motivo = erro; return true; }
            return false;
        }

        private static bool Melhor(float distancia, float perto, float melhorDistancia, float melhorPerto) =>
            distancia < melhorDistancia - Epsilon || Mathf.Abs(distancia - melhorDistancia) <= Epsilon && perto < melhorPerto;

        public static bool MirarPeca(MapaConstrucao mapa, Vector3 origemLocal, Vector3 direcaoLocal, float alcance, out int id)
        {
            id = 0;
            if (alcance <= 0f || direcaoLocal.sqrMagnitude < Epsilon * Epsilon) return false;
            Vector3 direcao = direcaoLocal.normalized;
            float melhor = alcance;
            bool achou = false;
            for (int i = 0; i < mapa.Dados.pecas.Count; i++)
            {
                PecaConstruida p = mapa.Dados.pecas[i];
                if (!mapa.Ativa(p) || !AcertaPeca(p, origemLocal, direcao, melhor, out float distancia)) continue;
                if (achou && distancia >= melhor) continue;
                melhor = distancia;
                id = p.id;
                achou = true;
            }
            return achou;
        }

        private static bool AcertaPeca(PecaConstruida p, Vector3 origem, Vector3 direcao, float alcance, out float distancia)
        {
            LugarPeca lugar = Lugar(p);
            Ponto(lugar, out Vector3 centro, out _);
            Vector3 minimo, maximo;
            float h = p.tipo == TiposPeca.MeiaParede ? 1.2f : p.tipo == TiposPeca.Cerca ? 0.85f : Andar;
            if (TiposPeca.EhBorda(p.tipo))
            {
                // Porta aberta continua selecionável no vão do seu encaixe.
                float rx = p.lado == 0 ? Celula * 0.5f : 0.06f;
                float rz = p.lado == 1 ? Celula * 0.5f : 0.06f;
                minimo = centro + new Vector3(-rx, 0f, -rz);
                maximo = centro + new Vector3(rx, h, rz);
            }
            else if (p.tipo == TiposPeca.Pilar || p.tipo == TiposPeca.EscadaMao)
            {
                float raio = p.tipo == TiposPeca.Pilar ? 0.12f : 0.25f;
                minimo = centro + new Vector3(-raio, 0f, -raio);
                maximo = centro + new Vector3(raio, Andar, raio);
            }
            else
            {
                float subida = p.tipo == TiposPeca.Escada ? Andar : p.tipo == TiposPeca.TelhadoInclinado ? Andar * 0.5f : 0f;
                minimo = centro + new Vector3(-Celula * 0.5f, -0.2f, -Celula * 0.5f);
                maximo = centro + new Vector3(Celula * 0.5f, subida, Celula * 0.5f);
            }
            float entrada = 0f, saida = alcance;
            bool acerta = Recortar(origem.x, direcao.x, minimo.x, maximo.x, ref entrada, ref saida) &&
                Recortar(origem.y, direcao.y, minimo.y, maximo.y, ref entrada, ref saida) &&
                Recortar(origem.z, direcao.z, minimo.z, maximo.z, ref entrada, ref saida);
            if (acerta && (p.tipo == TiposPeca.Escada || p.tipo == TiposPeca.TelhadoInclinado))
            {
                // Recorta também pelo plano inclinado: não seleciona o ar sobre a rampa.
                Direcao(p.giro, out int dx, out int dz);
                float subida = p.tipo == TiposPeca.Escada ? Andar : Andar * 0.5f;
                float plano = p.andar * Andar + (((origem.x - centro.x) * dx + (origem.z - centro.z) * dz) / Celula + 0.5f) * subida;
                float delta = direcao.y - (direcao.x * dx + direcao.z * dz) * subida / Celula;
                acerta = Recortar(origem.y - plano, delta, -0.2f, 0f, ref entrada, ref saida);
            }
            distancia = entrada;
            return acerta;
        }
    }
}

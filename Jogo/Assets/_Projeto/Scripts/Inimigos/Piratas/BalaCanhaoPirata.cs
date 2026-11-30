using System.Collections.Generic;
using Jogo.Audio;
using Jogo.Combate;
using Jogo.Construcao;
using Jogo.Core;
using Jogo.Jogador;
using Jogo.Mundo;
using UnityEngine;

namespace Jogo.Inimigos.Piratas
{
    /// <summary>
    /// Bala disparada pelo canhão do navio pirata (GDD 11.2): voo cinemático em arco usando
    /// <see cref="LogicaCanhaoPirata.PosicaoNoArco"/>, reaproveitada do <see cref="PoolPiratas"/>.
    /// Ao cair, aplica dano em área pequena nas peças da jangada e no jogador, com respingo/fumaça e áudio.
    /// </summary>
    public sealed class BalaCanhaoPirata : MonoBehaviour
    {
        private readonly List<Vector2Int> celulasAtingidas = new List<Vector2Int>(16);

        private Vector3 origem;
        private Vector3 velocidadeInicial;
        private float gravidade = 9.81f;
        private float duracaoVoo = 2f;
        private float tempo;
        private float danoJangada = 35f;
        private float danoJogador = 24f;
        private float raioDano = 2.4f;
        private bool voando;

        private void OnEnable() => OrigemFlutuante.Recentrou += AoRecentrar;

        private void OnDisable()
        {
            OrigemFlutuante.Recentrou -= AoRecentrar;
            voando = false;
        }

        private void AoRecentrar(Vector3 deslocamento) => origem += deslocamento;

        public void Disparar(
            Vector3 pontoSaida,
            Vector3 pontoAlvo,
            float tempoVoo,
            float gravidadeBala,
            float danoNaJangada,
            float danoNoJogador,
            float raio)
        {
            origem = pontoSaida;
            duracaoVoo = Mathf.Max(0.2f, tempoVoo);
            gravidade = Mathf.Max(1f, gravidadeBala);
            danoJangada = danoNaJangada;
            danoJogador = danoNoJogador;
            raioDano = Mathf.Max(0.5f, raio);
            velocidadeInicial = LogicaCanhaoPirata.VelocidadeParaAcertar(pontoSaida, pontoAlvo, duracaoVoo, gravidade);
            tempo = 0f;
            voando = true;
            transform.position = origem;
        }

        private void Update()
        {
            if (!voando) return;
            tempo += Time.deltaTime;
            float t = Mathf.Min(tempo, duracaoVoo);
            Vector3 pos = LogicaCanhaoPirata.PosicaoNoArco(origem, velocidadeInicial, t, gravidade);
            transform.position = pos;

            if (tempo >= duracaoVoo)
            {
                Explodir(pos);
                voando = false;
                PoolPiratas.DevolverBala(this);
            }
        }

        private void Explodir(Vector3 ponto)
        {
            SistemaAudio.Tocar("canhao_impacto", ponto);
            PoolPiratas.EmitirFumaca(ponto);

            Partida partida = Partida.Instancia;
            bool atingiuMadeira = false;

            if (partida != null && partida.Jangada != null)
            {
                atingiuMadeira = DanificarJangada(partida.Jangada, ponto);
            }

            if (atingiuMadeira)
                SistemaAudio.Tocar("madeira_quebra", ponto);

            // Respingo na superfície se caiu no mar ou perto da borda da jangada.
            Ondas ondas = Ondas.Instancia;
            float agua = ondas != null ? ondas.AlturaEm(ponto) : 0f;
            if (!atingiuMadeira || ponto.y <= agua + 0.8f)
                Respingos.Em(new Vector3(ponto.x, agua, ponto.z), 1.5f);

            // Dano no jogador se ficou dentro do raio de explosão.
            if (partida != null && partida.Jogador != null)
            {
                Vector3 posJogador = partida.Jogador.Transform.position;
                Vector3 delta = posJogador - ponto;
                delta.y *= 0.5f; // tolerância vertical leve (altura do corpo)
                if (delta.sqrMagnitude <= raioDano * raioDano)
                {
                    Vector3 dir = delta.sqrMagnitude > 1e-4f ? delta.normalized : Vector3.up;
                    partida.DanoNoJogador(
                        new Dano(danoJogador, TipoDano.Explosao, Faccao.Piratas, "navio_pirata", ponto, dir),
                        Textos.T("pirata.aviso_atingido"));
                    SensacaoCamera.TremerGolpe(true);
                }
            }

            // A explosão também alcança os outros jogadores; nunca redireciona o dano deles ao local.
            // Percorre de trás para frente: o atingido pode sair do registro ao receber dano.
            var jogadores = RegistroJogadores.Todos;
            for (int i = jogadores.Count - 1; i >= 0; i--)
            {
                if (i >= jogadores.Count) continue;
                IJogadorAlvo alvo = jogadores[i];
                if (alvo == null || (alvo is Object objeto && objeto == null) ||
                    alvo.Local || !alvo.Ativo) continue;
                Vector3 delta = alvo.Posicao - ponto;
                delta.y *= 0.5f;
                if (delta.sqrMagnitude > raioDano * raioDano) continue;
                IDanificavel receptor = alvo as IDanificavel;
                if (receptor == null && alvo is Component componente)
                    receptor = componente.GetComponentInParent<IDanificavel>();
                if (receptor == null) continue;
                Vector3 dir = delta.sqrMagnitude > 1e-4f ? delta.normalized : Vector3.up;
                receptor.ReceberDano(new Dano(danoJogador, TipoDano.Explosao, Faccao.Piratas, "navio_pirata", ponto, dir));
            }
        }

        private bool DanificarJangada(Jangada jangada, Vector3 ponto)
        {
            celulasAtingidas.Clear();
            var celulas = jangada.Dados.celulas;
            float raioQuad = raioDano * raioDano;

            // Coleta antes de aplicar dano: DanificarFundacao pode remover uma peça da lista.
            for (int i = 0; i < celulas.Count; i++)
            {
                var coord = new Vector2Int(celulas[i].x, celulas[i].z);
                Vector3 centro = jangada.PosicaoMundo(coord);
                Vector3 d = centro - ponto;
                d.y = 0f;
                if (d.sqrMagnitude <= raioQuad) celulasAtingidas.Add(coord);
            }

            if (celulasAtingidas.Count == 0) return false;

            for (int i = 0; i < celulasAtingidas.Count; i++)
            {
                Vector2Int coord = celulasAtingidas[i];
                Vector3 centro = jangada.PosicaoMundo(coord);
                float dist = Vector3.Distance(new Vector3(centro.x, 0f, centro.z), new Vector3(ponto.x, 0f, ponto.z));
                // Peça central recebe dano cheio; vizinhas na borda do raio recebem dano reduzido.
                float fator = Mathf.Lerp(1f, 0.5f, Mathf.Clamp01(dist / raioDano));
                var dano = new Dano(danoJangada * fator, TipoDano.Explosao, Faccao.Piratas, "navio_pirata", ponto, Vector3.down);
                jangada.DanificarFundacao(coord, in dano);
            }
            return true;
        }
    }
}

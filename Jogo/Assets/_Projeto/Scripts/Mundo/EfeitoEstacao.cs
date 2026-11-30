using Jogo.Construcao;
using Jogo.Core;
using UnityEngine;

namespace Jogo.Mundo
{
    /// <summary>
    /// Liga e desliga os sistemas de partículas de uma estação (fogo/fumaça na grelha,
    /// vapor no purificador) conforme o estado em <see cref="DadosEstacao"/>: só emite
    /// enquanto a estação está trabalhando (<c>Ocupada &amp;&amp; !Pronta</c>).
    ///
    /// Os sistemas de partículas já vêm configurados como prefabs filhos montados pelo editor
    /// (<c>MontarEstacoes</c>); aqui nenhum módulo é alterado em tempo de execução.
    /// </summary>
    public class EfeitoEstacao : MonoBehaviour
    {
        [SerializeField] private ParticleSystem[] sistemas;

        private DadosEstacao dados;
        private bool ativo;
        private bool inicializado;
        private ParticleSystem.Particle[] bufferParticulas;

        private void Awake()
        {
            if (sistemas == null || sistemas.Length == 0)
            {
                sistemas = GetComponentsInChildren<ParticleSystem>(true);
            }
            Aplicar(false, limpar: true);
        }

        private void Start()
        {
            PecaJangada peca = GetComponent<PecaJangada>();
            if (peca != null && peca.Jangada != null)
            {
                dados = peca.Jangada.Dados.Estacao(peca.Celula.x, peca.Andar, peca.Celula.y);
            }
            bool trabalhando = dados != null && dados.Ocupada && !dados.Pronta;
            Aplicar(trabalhando, limpar: !trabalhando);
            inicializado = true;
        }

        private void OnEnable() => OrigemFlutuante.Recentrou += AoRecentrar;

        private void OnDisable() => OrigemFlutuante.Recentrou -= AoRecentrar;

        private void Update()
        {
            if (!inicializado || dados == null) return;
            bool trabalhando = dados.Ocupada && !dados.Pronta;
            if (trabalhando == ativo) return;
            Aplicar(trabalhando, limpar: false);
        }

        private void Aplicar(bool ligar, bool limpar)
        {
            ativo = ligar;
            if (sistemas == null) return;

            for (int i = 0; i < sistemas.Length; i++)
            {
                ParticleSystem ps = sistemas[i];
                if (ps == null) continue;

                if (ligar)
                {
                    if (!ps.isPlaying) ps.Play(false);
                }
                else
                {
                    ps.Stop(false, limpar
                        ? ParticleSystemStopBehavior.StopEmittingAndClear
                        : ParticleSystemStopBehavior.StopEmitting);
                }
            }
        }

        private void AoRecentrar(Vector3 deslocamento)
        {
            if (sistemas == null) return;

            for (int i = 0; i < sistemas.Length; i++)
            {
                ParticleSystem ps = sistemas[i];
                if (ps == null || ps.particleCount <= 0) continue;
                if (ps.main.simulationSpace != ParticleSystemSimulationSpace.World) continue;

                int maximo = Mathf.Max(ps.main.maxParticles, 16);
                if (bufferParticulas == null || bufferParticulas.Length < maximo)
                {
                    bufferParticulas = new ParticleSystem.Particle[maximo];
                }

                int quantidade = ps.GetParticles(bufferParticulas);
                for (int j = 0; j < quantidade; j++)
                {
                    bufferParticulas[j].position += deslocamento;
                }
                ps.SetParticles(bufferParticulas, quantidade);
            }
        }
    }
}

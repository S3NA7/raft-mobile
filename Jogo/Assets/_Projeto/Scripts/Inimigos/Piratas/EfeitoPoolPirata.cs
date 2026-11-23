using Jogo.Core;
using UnityEngine;

namespace Jogo.Inimigos.Piratas
{
    /// <summary>
    /// Efeito de partículas curto reaproveitado via <see cref="PoolObjetos"/> (fumaça no cano, impacto ou
    /// bolhas ao afundar). Sem alocação no Update; devolve-se sozinho ao pool quando termina.
    /// </summary>
    public sealed class EfeitoPoolPirata : MonoBehaviour
    {
        [SerializeField] private ParticleSystem particulas;

        private PoolObjetos pool;
        private string chave;
        private float restante;
        private bool ativo;

        public void Configurar(ParticleSystem sistema) => particulas = sistema;

        public void Emitir(PoolObjetos dono, string chavePool, Vector3 posicao)
        {
            pool = dono;
            chave = chavePool;
            transform.position = posicao;
            if (particulas == null)
            {
                Devolver();
                return;
            }
            particulas.Clear(true);
            particulas.Play(true);
            var main = particulas.main;
            restante = main.duration + main.startLifetime.constantMax + 0.05f;
            ativo = true;
        }

        private void Update()
        {
            if (!ativo) return;
            restante -= Time.deltaTime;
            if (restante <= 0f) Devolver();
        }

        private void Devolver()
        {
            ativo = false;
            if (pool != null && !string.IsNullOrEmpty(chave)) pool.Devolver(chave, gameObject);
            else gameObject.SetActive(false);
        }

        private void OnDisable() => ativo = false;
    }
}

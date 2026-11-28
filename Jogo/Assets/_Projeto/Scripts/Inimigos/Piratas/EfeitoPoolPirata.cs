using Jogo.Core;
using UnityEngine;

namespace Jogo.Inimigos.Piratas
{
    /// <summary>
    /// Efeito de partículas reaproveitado via <see cref="PoolObjetos"/> (fumaça no cano, impacto,
    /// bolhas ao afundar ou fumaça fina contínua em pontos fracos destruídos). Sem alocação no Update;
    /// devolve-se ao pool quando termina ou quando o alvo some/desativa.
    /// </summary>
    public sealed class EfeitoPoolPirata : MonoBehaviour
    {
        [SerializeField] private ParticleSystem particulas;

        private PoolObjetos pool;
        private string chave;
        private float restante;
        private bool ativo;
        private bool continuo;
        private Transform seguindo;
        private Vector3 offsetSeguindo;

        public void Configurar(ParticleSystem sistema) => particulas = sistema;

        public void Emitir(PoolObjetos dono, string chavePool, Vector3 posicao)
        {
            pool = dono;
            chave = chavePool;
            continuo = false;
            seguindo = null;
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

        /// <summary>
        /// Liga o emissor em modo contínuo seguindo um transform (sem virar filho dele, para não ser
        /// destruído junto com o navio). Chame <see cref="PararEDevolver"/> ao encerrar.
        /// </summary>
        public void IniciarContinuo(PoolObjetos dono, string chavePool, Transform alvo, Vector3 offsetLocal)
        {
            pool = dono;
            chave = chavePool;
            continuo = true;
            seguindo = alvo;
            offsetSeguindo = offsetLocal;
            if (particulas == null || seguindo == null)
            {
                Devolver();
                return;
            }
            transform.position = seguindo.TransformPoint(offsetSeguindo);
            particulas.Clear(true);
            particulas.Play(true);
            ativo = true;
        }

        /// <summary>Interrompe a emissão contínua e devolve imediatamente o objeto ao pool.</summary>
        public void PararEDevolver()
        {
            if (particulas != null)
                particulas.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            Devolver();
        }

        private void Update()
        {
            if (!ativo) return;
            if (continuo)
            {
                if (seguindo == null || !seguindo.gameObject.activeInHierarchy)
                {
                    PararEDevolver();
                    return;
                }
                transform.position = seguindo.TransformPoint(offsetSeguindo);
                return;
            }

            restante -= Time.deltaTime;
            if (restante <= 0f) Devolver();
        }

        private void Devolver()
        {
            ativo = false;
            continuo = false;
            seguindo = null;
            if (pool != null && !string.IsNullOrEmpty(chave)) pool.Devolver(chave, gameObject);
            else gameObject.SetActive(false);
        }

        private void OnDisable()
        {
            ativo = false;
            continuo = false;
            seguindo = null;
        }
    }
}

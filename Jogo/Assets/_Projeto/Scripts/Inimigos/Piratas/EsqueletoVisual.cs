using UnityEngine;

namespace Jogo.Inimigos.Piratas
{
    /// <summary>
    /// Controle fino de animação dos esqueletos piratas e do chefe (FIX-01 / V2-04).
    /// Encapsula o <see cref="Animator"/> compartilhado sem nada no Update e sem alocação por quadro,
    /// pronto para uso com o <see cref="Jogo.Core.PoolObjetos"/>.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class EsqueletoVisual : MonoBehaviour
    {
        public static readonly int HashVelocidade = Animator.StringToHash("velocidade");
        public static readonly int HashAtacar = Animator.StringToHash("atacar");
        public static readonly int HashFerido = Animator.StringToHash("ferido");
        public static readonly int HashSurgir = Animator.StringToHash("surgir");
        public static readonly int HashMorrer = Animator.StringToHash("morrer");
        public static readonly int HashEstadoParado = Animator.StringToHash("Parado");

        [SerializeField] private Animator animador;

        private float ultimaVelocidade = -1f;
        private bool reiniciarAoAtivar;

        /// <summary>Referência ao Animator do modelo do esqueleto.</summary>
        public Animator Animador => animador;

        private void Awake()
        {
            ResolverAnimador();
        }

        private void OnEnable()
        {
            if (reiniciarAoAtivar)
            {
                reiniciarAoAtivar = false;
                AplicarReinicio();
            }
        }

        /// <summary>Usado pelo montador no editor para ligar o Animator do nó do modelo.</summary>
        public void ConfigurarAnimador(Animator referencia)
        {
            animador = referencia;
            if (animador != null)
            {
                animador.applyRootMotion = false;
                animador.cullingMode = AnimatorCullingMode.CullCompletely;
            }
        }

        /// <summary>Atualiza a velocidade normalizada de locomoção (0 = parado, ~0,5 = andar, ≥ 1 = correr).</summary>
        public void DefinirVelocidade(float velocidade)
        {
            if (float.IsNaN(velocidade) || float.IsInfinity(velocidade) || velocidade < 0f)
                velocidade = 0f;

            if (!AnimadorPronto()) return;
            if (Mathf.Approximately(velocidade, ultimaVelocidade)) return;

            ultimaVelocidade = velocidade;
            animador.SetFloat(HashVelocidade, velocidade);
        }

        /// <summary>Dispara a animação de ataque.</summary>
        public void Atacar()
        {
            if (!AnimadorPronto()) return;
            animador.SetTrigger(HashAtacar);
        }

        /// <summary>Dispara a animação de reação a golpe.</summary>
        public void Ferir()
        {
            if (!AnimadorPronto()) return;
            animador.SetTrigger(HashFerido);
        }

        /// <summary>Dispara a animação de morte e limpa gatilhos pendentes.</summary>
        public void Morrer()
        {
            if (!AnimadorPronto()) return;
            animador.ResetTrigger(HashAtacar);
            animador.ResetTrigger(HashFerido);
            animador.ResetTrigger(HashSurgir);
            ultimaVelocidade = 0f;
            animador.SetFloat(HashVelocidade, 0f);
            animador.SetTrigger(HashMorrer);
        }

        /// <summary>Dispara a animação de surgimento (levantar no convés ou na jangada).</summary>
        public void Surgir()
        {
            if (!AnimadorPronto()) return;
            animador.ResetTrigger(HashAtacar);
            animador.ResetTrigger(HashFerido);
            animador.ResetTrigger(HashMorrer);
            ultimaVelocidade = 0f;
            animador.SetFloat(HashVelocidade, 0f);
            animador.SetTrigger(HashSurgir);
        }

        /// <summary>Restaura o Animator ao estado inicial Parado para reutilização pelo PoolObjetos.</summary>
        public void Reiniciar()
        {
            ultimaVelocidade = 0f;
            ResolverAnimador();
            if (animador == null) return;

            if (!animador.isActiveAndEnabled)
            {
                reiniciarAoAtivar = true;
                return;
            }

            reiniciarAoAtivar = false;
            AplicarReinicio();
        }

        private void AplicarReinicio()
        {
            if (animador == null || !animador.isActiveAndEnabled) return;
            animador.ResetTrigger(HashAtacar);
            animador.ResetTrigger(HashFerido);
            animador.ResetTrigger(HashSurgir);
            animador.ResetTrigger(HashMorrer);
            animador.SetFloat(HashVelocidade, 0f);
            animador.Rebind();
            animador.Play(HashEstadoParado, 0, 0f);
            animador.Update(0f);
        }

        private bool AnimadorPronto()
        {
            if (animador == null) ResolverAnimador();
            return animador != null && animador.isActiveAndEnabled;
        }

        private void ResolverAnimador()
        {
            if (animador == null)
            {
                if (!TryGetComponent(out animador))
                    animador = GetComponentInChildren<Animator>(true);
            }
            if (animador != null)
                animador.applyRootMotion = false;
        }
    }
}

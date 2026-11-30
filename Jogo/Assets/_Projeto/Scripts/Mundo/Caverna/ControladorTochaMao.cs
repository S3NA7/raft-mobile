using Jogo.Jogador;
using UnityEngine;

namespace Jogo.Mundo.Caverna
{
    /// <summary>
    /// Garante que a <see cref="LuzTocha"/> e a chama de partículas no prefab da tocha só acendam
    /// quando a tocha estiver equipada na mão do jogador (filha da câmera/jogador), evitando que uma
    /// cópia solta no cenário roube a única luz pontual global do shader <c>Jogo/Toon</c>.
    /// Zero alocação de memória por quadro (não usa Update).
    /// </summary>
    [DisallowMultipleComponent]
    public class ControladorTochaMao : MonoBehaviour
    {
        [SerializeField] private LuzTocha luzTocha;
        [SerializeField] private GameObject visualChama;
        [SerializeField] private ParticleSystem[] particulasChama;

        private bool particulasBuscadas;

        private void Awake()
        {
            GarantirReferencias();
        }

        private void OnEnable()
        {
            GarantirReferencias();

            bool naMao = GetComponentInParent<Camera>() != null
                      || GetComponentInParent<JogadorControle>() != null;

            if (luzTocha != null) luzTocha.enabled = naMao;
            if (visualChama != null) visualChama.SetActive(naMao);

            if (particulasChama == null) return;

            for (int i = 0; i < particulasChama.Length; i++)
            {
                ParticleSystem ps = particulasChama[i];
                if (ps == null) continue;

                if (naMao)
                {
                    ps.Clear(withChildren: false);
                    ps.Play(withChildren: false);
                }
                else
                {
                    ps.Stop(withChildren: false, ParticleSystemStopBehavior.StopEmittingAndClear);
                }
            }
        }

        private void OnDisable()
        {
            if (luzTocha != null && luzTocha.enabled) luzTocha.enabled = false;

            if (particulasChama == null) return;
            for (int i = 0; i < particulasChama.Length; i++)
            {
                ParticleSystem ps = particulasChama[i];
                if (ps != null)
                    ps.Stop(withChildren: false, ParticleSystemStopBehavior.StopEmittingAndClear);
            }
        }

        private void GarantirReferencias()
        {
            if (luzTocha == null) luzTocha = GetComponentInChildren<LuzTocha>(true);
            if (!particulasBuscadas)
            {
                particulasBuscadas = true;
                if ((particulasChama == null || particulasChama.Length == 0) && visualChama != null)
                    particulasChama = visualChama.GetComponentsInChildren<ParticleSystem>(true);
            }
        }
    }
}

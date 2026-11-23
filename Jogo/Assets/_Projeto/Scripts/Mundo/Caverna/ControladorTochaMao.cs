using Jogo.Jogador;
using UnityEngine;

namespace Jogo.Mundo.Caverna
{
    /// <summary>
    /// Garante que a <see cref="LuzTocha"/> no prefab da tocha só acenda a luz global do shader
    /// <c>Jogo/Toon</c> quando a tocha estiver equipada na mão do jogador (filha da câmera/jogador),
    /// evitando que uma cópia solta no cenário roube a única luz pontual global.
    /// </summary>
    [DisallowMultipleComponent]
    public class ControladorTochaMao : MonoBehaviour
    {
        [SerializeField] private LuzTocha luzTocha;
        [SerializeField] private GameObject visualChama;

        private void OnEnable()
        {
            bool naMao = GetComponentInParent<Camera>() != null
                      || GetComponentInParent<JogadorControle>() != null;

            if (luzTocha == null) luzTocha = GetComponent<LuzTocha>();
            if (luzTocha != null) luzTocha.enabled = naMao;
            if (visualChama != null) visualChama.SetActive(naMao);
        }

        private void OnDisable()
        {
            if (luzTocha != null && luzTocha.enabled) luzTocha.enabled = false;
        }
    }
}

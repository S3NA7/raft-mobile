using Jogo.Mundo;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Jogo.Puzzles
{
    /// <summary>
    /// Colocado na raiz única de uma cena aditiva (como <c>PuzzlesTeste.unity</c>):
    /// quando carregada aditivamente junto à cena principal/estresse, registra-se na
    /// <see cref="OrigemFlutuante"/> para acompanhar o mundo sem desvios (GDD seção 0.1).
    /// </summary>
    [DisallowMultipleComponent]
    public class RaizCenaAditivaPuzzle : MonoBehaviour
    {
        private bool registrada;

        private void OnEnable()
        {
            if (transform.parent != null) return;
            if (gameObject.scene != SceneManager.GetActiveScene())
            {
                OrigemFlutuante.RegistrarRaiz(transform);
                registrada = true;
            }
        }

        private void OnDisable()
        {
            if (!registrada) return;
            OrigemFlutuante.RemoverRaiz(transform);
            registrada = false;
        }
    }
}

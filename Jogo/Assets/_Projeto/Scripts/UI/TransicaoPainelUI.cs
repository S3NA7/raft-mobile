using UnityEngine;

namespace Jogo.UI
{
    /// <summary>Desliza e desvanece o painel. Aberto representa a intenção, inclusive durante a saída.</summary>
    public sealed class TransicaoPainelUI : MonoBehaviour
    {
        private RectTransform rect;
        private CanvasGroup grupo;
        private Vector2 destino;
        private float progresso;
        public bool Aberto { get; private set; }
        public bool Visivel => gameObject.activeSelf;

        public void Preparar()
        {
            rect = (RectTransform)transform;
            destino = rect.anchoredPosition;
            grupo = gameObject.AddComponent<CanvasGroup>();
            grupo.alpha = 0f;
            grupo.interactable = grupo.blocksRaycasts = false;
            gameObject.SetActive(false);
        }

        public void Mostrar(bool abrir)
        {
            Aberto = abrir;
            grupo.interactable = abrir;
            // A superfície continua recebendo toque na saída para não vazar cliques para o mundo.
            grupo.blocksRaycasts = true;
            if (abrir)
            {
                gameObject.SetActive(true);
                Aplicar();
            }
        }

        public void Concluir()
        {
            progresso = Aberto ? 1f : 0f;
            Aplicar();
            if (!Aberto) gameObject.SetActive(false);
        }

        private void Update()
        {
            if (Aberto && progresso >= 1f) return;
            progresso = Mathf.MoveTowards(progresso, Aberto ? 1f : 0f, Time.unscaledDeltaTime / 0.18f);
            Aplicar();
            if (!Aberto && progresso <= 0f) gameObject.SetActive(false);
        }

        private void Aplicar()
        {
            float suave = progresso * progresso * (3f - 2f * progresso);
            grupo.alpha = suave;
            rect.anchoredPosition = destino + Vector2.down * (42f * (1f - suave));
        }
    }
}

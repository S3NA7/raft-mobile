using UnityEngine;
namespace Jogo.UI
{
    /// <summary>Mantém a interface dentro da área segura da tela (longe do entalhe da câmera e das bordas curvas).</summary>
    public class AreaSegura : MonoBehaviour
    {
        private Rect ultimaArea;
        private Vector2Int ultimaTela;

        private void Update()
        {
            Rect area = Screen.safeArea;
            var tela = new Vector2Int(Screen.width, Screen.height);
            if (area == ultimaArea && tela == ultimaTela) return;
            ultimaArea = area;
            ultimaTela = tela;
            if (tela.x <= 0 || tela.y <= 0) return;

            var rect = (RectTransform)transform;
            rect.anchorMin = new Vector2(area.xMin / tela.x, area.yMin / tela.y);
            rect.anchorMax = new Vector2(area.xMax / tela.x, area.yMax / tela.y);
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }
    }
}


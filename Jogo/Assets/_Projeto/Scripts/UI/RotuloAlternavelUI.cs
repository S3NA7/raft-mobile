using TMPro;
using UnityEngine;

namespace Jogo.UI
{
    /// <summary>
    /// Rótulo de texto fixo com as duas versões prontas: clara com contorno (sobre madeira) e escura sem contorno
    /// (sobre latão). Trocar o material de um texto na hora faz o TextMesh Pro recalcular a margem das letras, e isso
    /// cria lixo (TMP_ShaderUtilities.GetPadding). Aqui só muda qual das duas versões aparece.
    /// </summary>
    public sealed class RotuloAlternavelUI
    {
        public TextMeshProUGUI Claro { get; }
        public TextMeshProUGUI Escuro { get; }

        public RotuloAlternavelUI(TextMeshProUGUI rotulo)
        {
            Claro = rotulo;
            Escuro = Object.Instantiate(rotulo, rotulo.transform.parent);
            Escuro.name = rotulo.name + " escuro";
            EstiloUI.Tipografia(Claro, true, true);
            EstiloUI.Tipografia(Escuro, true, false);
            Claro.color = TemaUI.TextoClaro;
            Escuro.color = TemaUI.TextoEscuro;
            Claro.canvasRenderer.cullTransparentMesh = true; // a versão escondida não é desenhada
            Escuro.canvasRenderer.cullTransparentMesh = true;
        }

        public void Mostrar(bool escuro)
        {
            Claro.canvasRenderer.SetAlpha(escuro ? 0f : 1f);
            Escuro.canvasRenderer.SetAlpha(escuro ? 1f : 0f);
        }
    }
}

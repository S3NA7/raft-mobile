using UnityEngine;
using UnityEngine.UI;

namespace Jogo.UI
{
    /// <summary>
    /// Botão com a mesma troca de cor do Button do Unity (mesmas cores e mesmo tempo), sem criar lixo. O original chama
    /// Graphic.CrossFadeColor, que cria um evento e uma corrotina a cada troca. Ao fechar um painel, todos os botões
    /// dele trocam de cor juntos: eram ~190 dos 246 B por quadro medidos nas telas em 30/11/2026.
    /// </summary>
    public sealed class BotaoUI : Button
    {
        private Color corInicial, corFinal;
        private float tempo, duracao;
        private bool mudando;

        protected override void DoStateTransition(SelectionState estado, bool instantaneo)
        {
            if (transition != Transition.ColorTint)
            {
                base.DoStateTransition(estado, instantaneo);
                return;
            }
            if (!gameObject.activeInHierarchy) return;

            ColorBlock cores = colors;
            Color cor;
            switch (estado)
            {
                case SelectionState.Highlighted: cor = cores.highlightedColor; break;
                case SelectionState.Pressed: cor = cores.pressedColor; break;
                case SelectionState.Selected: cor = cores.selectedColor; break;
                case SelectionState.Disabled: cor = cores.disabledColor; break;
                default: cor = cores.normalColor; break;
            }
            MudarCor(cor * cores.colorMultiplier, instantaneo ? 0f : cores.fadeDuration);
        }

        protected override void InstantClearState()
        {
            // O original volta para branco e limpa o estado do toque (campos privados dele). Com a cor já branca, ele
            // só limpa o estado e não cria a animação.
            if (transition == Transition.ColorTint) MudarCor(Color.white, 0f);
            base.InstantClearState();
        }

        private void MudarCor(Color cor, float segundos)
        {
            mudando = false;
            if (targetGraphic == null) return;
            CanvasRenderer desenho = targetGraphic.canvasRenderer;
            corInicial = desenho.GetColor();
            if (corInicial.Equals(cor)) return;
            if (segundos <= 0f)
            {
                desenho.SetColor(cor);
                return;
            }
            corFinal = cor;
            tempo = 0f;
            duracao = segundos;
            mudando = true;
        }

        private void Update()
        {
            if (mudando) Avancar(Time.unscaledDeltaTime);
        }

        /// <summary>Avança a troca de cor (o Update chama; os testes também).</summary>
        public void Avancar(float segundos)
        {
            if (!mudando) return;
            if (targetGraphic == null)
            {
                mudando = false;
                return;
            }
            tempo += segundos;
            float t = Mathf.Clamp01(tempo / duracao);
            targetGraphic.canvasRenderer.SetColor(Color.Lerp(corInicial, corFinal, t));
            if (t >= 1f) mudando = false;
        }
    }
}

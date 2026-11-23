using Jogo.Core;
using Jogo.Mundo;
using UnityEngine;
using UnityEngine.UI;

namespace Jogo.UI
{
    /// <summary>
    /// Termômetro (E4, GDD seções 9 e 15): ícone pequeno ao lado do status que só aparece com calor 1 ou
    /// mais, na cor do nível (claro, latão, perigo), e pulsa no nível 3. Nenhuma barra nova.
    /// </summary>
    public partial class HUD
    {
        private Image termometro;
        private int nivelCalorMostrado = -1;

        private void CriarCalor()
        {
            // Logo abaixo da insígnia do nível (à direita da placa de status), sem cobrir a bússola.
            termometro = Imagem("Termometro", dinamico, CimaEsquerda, new Vector2(426f, -118f), Vector2.one * 40f,
                IconeTemaOuReserva("ic_calor", "alerta"), TemaUI.TextoClaro);
            termometro.preserveAspect = true;
            termometro.raycastTarget = false;
            termometro.gameObject.SetActive(false);
        }

        private void AtualizarCalor()
        {
            VerificarReceitasAprendidas(); // E5: blueprint aprendido aparece na mochila
            if (termometro == null) return;
            int nivel = SistemaCalor.NivelAtual;
            if (nivel != nivelCalorMostrado)
            {
                nivelCalorMostrado = nivel;
                termometro.gameObject.SetActive(nivel >= 1);
                // Vermelho só com dano de verdade (roupa térmica no nível 3 = latão, sem pulsar).
                termometro.color = SistemaCalor.TomandoDano ? TemaUI.Perigo : nivel >= 2 ? TemaUI.Latao : TemaUI.TextoClaro;
                termometro.rectTransform.localScale = Vector3.one;
            }
            if (SistemaCalor.TomandoDano)
            {
                float pulso = 1f + 0.12f * Mathf.Sin(Time.unscaledTime * 7f);
                termometro.rectTransform.localScale = new Vector3(pulso, pulso, 1f);
            }
        }
    }
}

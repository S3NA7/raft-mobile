using Jogo.Combate;
using Jogo.Core;
using Jogo.Itens;
using UnityEngine;
using UnityEngine.UI;
using Superficie = Jogo.UI.EstiloUI.Superficie;

namespace Jogo.UI
{
    public partial class HUD
    {
        private Image placaAlvoVida, preenchimentoAlvoVida;
        private AlvoCombate alvoVida;
        private Arma armaLigada;
        private double esconderAlvoEm;
        private float fracaoAlvoAnterior = -1f;
        private string rotuloCombateAnterior;

        private void CriarAlvoVida()
        {
            placaAlvoVida = Placa("Vida do alvo", dinamico, CimaMeio, new Vector2(0f, -76f), new Vector2(190f, 14f), Superficie.Painel);
            preenchimentoAlvoVida = Placa("Preenchimento vida alvo", placaAlvoVida.transform, Meio, Vector2.zero, new Vector2(180f, 6f), Superficie.Preenchimento);
            preenchimentoAlvoVida.color = TemaUI.BarraVida;
            preenchimentoAlvoVida.rectTransform.pivot = new Vector2(0f, 0.5f);
            preenchimentoAlvoVida.rectTransform.anchoredPosition = new Vector2(-90f, 0f);
            placaAlvoVida.raycastTarget = preenchimentoAlvoVida.raycastTarget = false;
            placaAlvoVida.gameObject.SetActive(false);
        }
        private void DesligarAlvoVida()
        {
            if (armaLigada != null) armaLigada.Acertou -= AoAcertarAlvo;
            armaLigada = null; alvoVida = null;
            if (placaAlvoVida != null) placaAlvoVida.gameObject.SetActive(false);
        }
        private void AoAcertarAlvo(AlvoCombate alvo)
        {
            alvoVida = alvo;
            var config = ConfiguracaoCombate.Atual;
            esconderAlvoEm = Time.timeAsDouble + (config != null ? config.duracaoBarraAlvo : 3f);
            fracaoAlvoAnterior = -1f;
        }
        private void AtualizarAlvoVida()
        {
            var arma = ferramentas != null ? ferramentas.Combate : null;
            if (armaLigada != arma)
            {
                DesligarAlvoVida(); armaLigada = arma;
                if (armaLigada != null) armaLigada.Acertou += AoAcertarAlvo;
            }
            bool mostrar = alvoVida != null && alvoVida.Vida != null && Time.timeAsDouble < esconderAlvoEm;
            if (placaAlvoVida.gameObject.activeSelf != mostrar) placaAlvoVida.gameObject.SetActive(mostrar);
            if (mostrar)
            {
                float fracao = alvoVida.Vida.Atual / Mathf.Max(1f, alvoVida.Vida.Maximo);
                if (!Mathf.Approximately(fracao, fracaoAlvoAnterior))
                { fracaoAlvoAnterior = fracao; preenchimentoAlvoVida.rectTransform.sizeDelta = new Vector2(180f * fracao, 6f); }
            }
            // Reutiliza o botão e a barra de carga existentes; nenhuma ação nova na tela.
            string chave = arma != null && arma.Canhao != null ? "combate.atirar" : ferramentas == null ? "hud.gancho" :
                ferramentas.Acao == AcaoPrincipal.Distancia ? "combate.mirar" :
                ferramentas.Acao == AcaoPrincipal.Sinalizador ? "combate.sinalizar" :
                ferramentas.Acao == AcaoPrincipal.CorpoACorpo ? "hud.atacar" :
                ferramentas.Acao == AcaoPrincipal.Vara ? "hud.pescar" : "hud.gancho";
            string texto = Textos.T(chave);
            if (rotuloCombateAnterior != texto || rotuloPrincipal.text != texto)
            { rotuloCombateAnterior = texto; rotuloPrincipal.text = texto; }
            if (arma != null && arma.Carga > 0f)
            {
                carga.enabled = true;
                carga.rectTransform.sizeDelta = new Vector2(140f * arma.Carga, 12f);
            }
        }
    }
}

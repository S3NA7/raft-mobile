using System.Collections.Generic;
using Jogo.Core;
using Jogo.Progressao;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Superficie = Jogo.UI.EstiloUI.Superficie;

namespace Jogo.UI
{
    /// <summary>
    /// HUD de progressão (E2, GDD seções 5 e 15):
    /// - número pequeno do nível ao lado direito do status + barra fininha de XP embaixo;
    /// - faixa curta "Nível X!" no topo central por 2 s (com o que liberou, se houver).
    /// Zero alocação por quadro; usa TemaUI e TMP no estilo do P6.
    /// </summary>
    public partial class HUD
    {
        private const float LarguraBarraXP = 66f;
        private const float DuracaoFaixaNivel = 2f;
        private const float FadeSaidaFaixaNivel = 0.35f;

        private TextMeshProUGUI textoNivel;
        private Image barraXP;
        private int ultimoNivelExibido = -1;
        private float xpFracaoExibida = -1f;
        private float pulsoNivel;

        private Image faixaNivel;
        private CanvasGroup grupoFaixaNivel;
        private TextMeshProUGUI textoFaixaNivel;
        private TextMeshProUGUI textoFaixaDesbloqueio;
        private float tempoFaixaNivel;

        private SistemaProgressao progressaoLigada;
        private readonly List<DesbloqueioNivel> bufferDesbloqueiosHud = new List<DesbloqueioNivel>(4);

        /// <summary>
        /// Busca um ícone novo pelo nome no TemaUI (ex.: "ic_ilha"). Enquanto ainda não foi baixado,
        /// cai num ícone real já existente no tema para manter o visual do P6.
        /// </summary>
        private static Sprite IconeTemaOuReserva(string nomeNoTema, string reservaExistente)
        {
            TemaUI tema = EstiloUI.Tema;
            if (tema != null)
            {
                Sprite novo = tema.Icone(nomeNoTema);
                if (novo != null) return novo;
            }
            return EstiloUI.Icone(reservaExistente);
        }

        private void CriarNivel()
        {
            // Insígnia compacta ao lado direito da placa de status (X 382..470, Y -23..-95):
            // fica acima da mochila em 16:9 e bem longe da bússola no topo central.
            Image placa = Placa("Nivel fundo", raiz, CimaEsquerda, new Vector2(426f, -59f), new Vector2(88f, 72f), Superficie.Painel);
            placa.color = new Color(1f, 1f, 1f, 0.82f);

            Texto("Nivel rotulo", raiz, CimaEsquerda, new Vector2(426f, -35f), new Vector2(74f, 18f),
                Textos.T("hud.nivel_abrev"), 13f, TemaUI.Latao, true, TextAlignmentOptions.Center, true);

            textoNivel = Texto("Nivel numero", dinamico, CimaEsquerda, new Vector2(426f, -57f), new Vector2(76f, 32f),
                "", 26f, TemaUI.TextoClaro, true, TextAlignmentOptions.Center, true);

            Placa("XP trilho", raiz, CimaEsquerda, new Vector2(426f, -81f), new Vector2(LarguraBarraXP + 4f, 8f), Superficie.Trilho);
            barraXP = Placa("XP preenchimento", dinamico, CimaEsquerda, new Vector2(426f - LarguraBarraXP * 0.5f, -81f),
                new Vector2(LarguraBarraXP, 5f), Superficie.Preenchimento);
            barraXP.rectTransform.pivot = new Vector2(0f, 0.5f);
            barraXP.color = TemaUI.Latao;

            // Faixa curta "Nível X!" no topo central (2 s + fade suave). Desativada em repouso.
            // Posicionada entre a bússola (y -12..-56) e os avisos (y -133..-197) sem sobrepor.
            faixaNivel = Placa("Faixa nivel", dinamico, CimaMeio, new Vector2(0f, -97f), new Vector2(460f, 66f), Superficie.Painel);
            Image icone = Imagem("Icone", faixaNivel.transform, Meio, new Vector2(-190f, 0f), Vector2.one * 36f,
                IconeTemaOuReserva("ic_xp", "seta"), TemaUI.Latao);
            icone.preserveAspect = true;

            textoFaixaNivel = Texto("Titulo", faixaNivel.transform, Meio, new Vector2(14f, 11f), new Vector2(360f, 32f),
                "", 26f, TemaUI.Latao, true, TextAlignmentOptions.Center, true);
            textoFaixaDesbloqueio = Texto("Desbloqueio", faixaNivel.transform, Meio, new Vector2(14f, -15f), new Vector2(360f, 24f),
                "", 18f, TemaUI.TextoClaro, false, TextAlignmentOptions.Center, true);

            grupoFaixaNivel = faixaNivel.gameObject.AddComponent<CanvasGroup>();
            grupoFaixaNivel.alpha = 0f;
            grupoFaixaNivel.blocksRaycasts = false;
            faixaNivel.gameObject.SetActive(false);

            dinamico.SetAsLastSibling();
        }

        private void IniciarNivel()
        {
            VincularProgressao(SistemaProgressao.Garantir());
        }

        private void DesligarNivel()
        {
            if (progressaoLigada == null) return;
            progressaoLigada.NivelSubiu -= AoSubirNivel;
            progressaoLigada = null;
        }

        private void VincularProgressao(SistemaProgressao sistema)
        {
            if (sistema == null || progressaoLigada == sistema) return;
            DesligarNivel();
            progressaoLigada = sistema;
            progressaoLigada.NivelSubiu += AoSubirNivel;
        }

        private void AoSubirNivel(int novoNivel)
        {
            pulsoNivel = 1f;
            if (faixaNivel == null) return;

            textoFaixaNivel.text = Textos.F("hud.nivel_subiu", novoNivel);

            string nomeLiberado = ObterTextoDesbloqueios(novoNivel);
            bool temDesbloqueio = !string.IsNullOrEmpty(nomeLiberado);
            textoFaixaDesbloqueio.gameObject.SetActive(temDesbloqueio);
            if (temDesbloqueio)
            {
                textoFaixaDesbloqueio.text = Textos.F("hud.nivel_liberado", nomeLiberado);
                textoFaixaNivel.rectTransform.anchoredPosition = new Vector2(14f, 11f);
                faixaNivel.rectTransform.sizeDelta = new Vector2(460f, 66f);
            }
            else
            {
                textoFaixaNivel.rectTransform.anchoredPosition = new Vector2(14f, 0f);
                faixaNivel.rectTransform.sizeDelta = new Vector2(360f, 52f);
            }

            tempoFaixaNivel = DuracaoFaixaNivel + FadeSaidaFaixaNivel;
            grupoFaixaNivel.alpha = 1f;
            faixaNivel.gameObject.SetActive(true);
        }

        private string ObterTextoDesbloqueios(int nivel)
        {
            if (progressaoLigada == null) return null;

            IReadOnlyList<DesbloqueioNivel> lista = progressaoLigada.UltimosDesbloqueios;
            if (lista == null || lista.Count == 0)
            {
                progressaoLigada.DesbloqueiosDoNivel(nivel, bufferDesbloqueiosHud);
                lista = bufferDesbloqueiosHud;
            }
            if (lista.Count == 0) return null;

            string primeiro = NomeDesbloqueio(lista[0]);
            if (lista.Count == 1) return primeiro;

            // Caso raro (subir vários níveis de uma vez com mais de um marco): junta os nomes.
            string combinado = primeiro;
            for (int i = 1; i < lista.Count; i++)
            {
                string nome = NomeDesbloqueio(lista[i]);
                if (!string.IsNullOrEmpty(nome))
                    combinado = string.IsNullOrEmpty(combinado) ? nome : combinado + " · " + nome;
            }
            return combinado;
        }

        private static string NomeDesbloqueio(DesbloqueioNivel desbloqueio)
        {
            if (!string.IsNullOrEmpty(desbloqueio.chaveTexto) && Textos.Tentar(desbloqueio.chaveTexto, out string texto))
                return texto;
            return desbloqueio.id;
        }

        private void AtualizarNivel()
        {
            if (progressaoLigada == null && SistemaProgressao.Instancia != null)
                VincularProgressao(SistemaProgressao.Instancia);

            int nivel = progressaoLigada != null ? progressaoLigada.Nivel : 1;
            float alvoFracao = progressaoLigada != null ? progressaoLigada.FracaoNivel : 0f;

            if (nivel != ultimoNivelExibido)
            {
                ultimoNivelExibido = nivel;
                textoNivel.SetText("{0}", nivel);
            }

            float dt = Time.unscaledDeltaTime;
            if (xpFracaoExibida < 0f) xpFracaoExibida = alvoFracao;
            float exibido = Mathf.Lerp(xpFracaoExibida, alvoFracao, 1f - Mathf.Exp(-10f * dt));
            if (Mathf.Abs(exibido - alvoFracao) < 0.0005f) exibido = alvoFracao;

            float largura = exibido * LarguraBarraXP;
            if (barraXP.rectTransform.sizeDelta.x != largura)
                barraXP.rectTransform.sizeDelta = new Vector2(largura, 5f);
            xpFracaoExibida = exibido;
            barraXP.enabled = exibido > 0.002f;

            if (pulsoNivel > 0f)
            {
                pulsoNivel = Mathf.Max(0f, pulsoNivel - dt * 3f);
                float escala = 1f + Mathf.Sin(pulsoNivel * Mathf.PI) * 0.25f;
                textoNivel.rectTransform.localScale = new Vector3(escala, escala, 1f);
                if (pulsoNivel <= 0f) textoNivel.rectTransform.localScale = Vector3.one;
            }

            if (tempoFaixaNivel > 0f)
            {
                tempoFaixaNivel -= dt;
                if (tempoFaixaNivel <= 0f)
                {
                    tempoFaixaNivel = 0f;
                    grupoFaixaNivel.alpha = 0f;
                    if (faixaNivel.gameObject.activeSelf) faixaNivel.gameObject.SetActive(false);
                }
                else
                {
                    float alfa = tempoFaixaNivel < FadeSaidaFaixaNivel
                        ? Mathf.Clamp01(tempoFaixaNivel / FadeSaidaFaixaNivel)
                        : 1f;
                    grupoFaixaNivel.alpha = alfa;
                }
            }
        }
    }
}

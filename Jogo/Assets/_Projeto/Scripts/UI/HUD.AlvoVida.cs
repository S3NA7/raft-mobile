using Jogo.Combate;
using Jogo.Core;
using Jogo.Inimigos;
using Jogo.Inimigos.Piratas;
using Jogo.Itens;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Superficie = Jogo.UI.EstiloUI.Superficie;

namespace Jogo.UI
{
    /// <summary>
    /// Barra de vida compacta do alvo em combate (E6 / M3-01): aparece apenas durante engajamento ativo,
    /// com placa 9-slice do TemaUI, ícone de facção/tipo, nome em Fredoka com contorno e barra suavizada.
    /// Zero alocação e zero GetComponent no Update.
    /// </summary>
    public partial class HUD
    {
        private const float LarguraBarraAlvo = 208f;

        private Image placaAlvoVida;
        private Image iconeAlvoVida;
        private Image preenchimentoAlvoVida;
        private TextMeshProUGUI nomeAlvoVida;
        private AlvoCombate alvoVida;
        private AlvoCombate alvoIdentificado;
        private Arma armaLigada;
        private double esconderAlvoEm;
        private bool morteAlvoRegistrada;
        private float fracaoAlvoExibida = -1f;
        private string chaveCombateAnterior;
        private string rotuloCombateAnterior;

        private void CriarAlvoVida()
        {
            // Compacta no topo central, abaixo da bússola e acima dos avisos.
            placaAlvoVida = Placa("Vida do alvo", dinamico, CimaMeio, new Vector2(0f, FaixaBarraY), new Vector2(284f, 52f), Superficie.Painel);
            placaAlvoVida.color = new Color(1f, 1f, 1f, 0.90f);

            iconeAlvoVida = Imagem("Icone alvo", placaAlvoVida.transform, Meio, new Vector2(-115f, 0f), Vector2.one * 30f,
                EstiloUI.Icone("alerta"), TemaUI.Perigo);
            iconeAlvoVida.preserveAspect = true;

            nomeAlvoVida = Texto("Nome alvo", placaAlvoVida.transform, Meio, new Vector2(18f, 11f), new Vector2(212f, 22f),
                "", 18f, TemaUI.TextoClaro, true, TextAlignmentOptions.MidlineLeft, true);

            Placa("Trilho vida alvo", placaAlvoVida.transform, Meio, new Vector2(18f, -11f),
                new Vector2(LarguraBarraAlvo + 4f, 12f), Superficie.Trilho);

            preenchimentoAlvoVida = Placa("Preenchimento vida alvo", placaAlvoVida.transform, Meio,
                new Vector2(18f - LarguraBarraAlvo * 0.5f, -11f), new Vector2(LarguraBarraAlvo, 8f), Superficie.Preenchimento);
            preenchimentoAlvoVida.color = TemaUI.BarraVida;
            preenchimentoAlvoVida.rectTransform.pivot = new Vector2(0f, 0.5f);

            placaAlvoVida.gameObject.SetActive(false);
            dinamico.SetAsLastSibling();
        }

        private void DesligarAlvoVida()
        {
            if (armaLigada != null) armaLigada.Acertou -= AoAcertarAlvo;
            armaLigada = null;
            alvoVida = null;
            alvoIdentificado = null;
            morteAlvoRegistrada = false;
            fracaoAlvoExibida = -1f;
            if (placaAlvoVida != null) placaAlvoVida.gameObject.SetActive(false);
        }

        private void AoAcertarAlvo(AlvoCombate alvo)
        {
            bool mudouAlvo = alvo != alvoIdentificado;
            alvoVida = alvo;
            morteAlvoRegistrada = false;
            var config = ConfiguracaoCombate.Atual;
            esconderAlvoEm = Time.timeAsDouble + (config != null ? config.duracaoBarraAlvo : 3f);

            if (mudouAlvo)
            {
                alvoIdentificado = alvo;
                fracaoAlvoExibida = -1f;
                AtualizarIdentidadeAlvo(alvo);
            }
        }

        private void AtualizarIdentidadeAlvo(AlvoCombate alvo)
        {
            if (alvo == null || iconeAlvoVida == null || nomeAlvoVida == null) return;

            if (alvo.GetComponent<Tubarao>() != null || (alvo.Vida != null && alvo.Vida.Faccao == Faccao.Fauna))
            {
                iconeAlvoVida.sprite = EstiloUI.Icone("alerta");
                iconeAlvoVida.color = TemaUI.Perigo;
                nomeAlvoVida.text = Textos.T("combate.alvo_tubarao");
                return;
            }

            if (alvo.GetComponent<AtiradorPirata>() != null || alvo.GetComponentInParent<AtiradorPirata>() != null)
            {
                iconeAlvoVida.sprite = IconeTemaOuReserva("ic_navio", "alerta");
                iconeAlvoVida.color = TemaUI.Perigo;
                nomeAlvoVida.text = Textos.T("combate.alvo_atirador");
                return;
            }

            PontoFracoNavio pontoFraco = alvo.GetComponent<PontoFracoNavio>();
            if (pontoFraco == null) pontoFraco = alvo.GetComponentInParent<PontoFracoNavio>();
            if (pontoFraco != null)
            {
                iconeAlvoVida.color = TemaUI.Latao;
                switch (pontoFraco.Tipo)
                {
                    case TipoPontoFraco.Mastro:
                        iconeAlvoVida.sprite = EstiloUI.Icone("vela");
                        nomeAlvoVida.text = Textos.T("combate.alvo_mastro");
                        break;
                    case TipoPontoFraco.Leme:
                        iconeAlvoVida.sprite = IconeTemaOuReserva("ic_navio", "vela");
                        nomeAlvoVida.text = Textos.T("combate.alvo_leme");
                        break;
                    default:
                        iconeAlvoVida.sprite = IconeTemaOuReserva("ic_navio", "alerta");
                        nomeAlvoVida.text = Textos.T("combate.alvo_canhao");
                        break;
                }
                return;
            }

            if (alvo.Vida != null && alvo.Vida.Faccao == Faccao.Piratas)
            {
                iconeAlvoVida.sprite = IconeTemaOuReserva("ic_navio", "alerta");
                iconeAlvoVida.color = TemaUI.Perigo;
                nomeAlvoVida.text = Textos.T("combate.alvo_pirata");
                return;
            }

            iconeAlvoVida.sprite = EstiloUI.Icone("lanca");
            iconeAlvoVida.color = TemaUI.TextoClaro;
            nomeAlvoVida.text = Textos.T("combate.alvo_padrao");
        }

        private void AtualizarAlvoVida()
        {
            var arma = ferramentas != null ? ferramentas.Combate : null;
            if (armaLigada != arma)
            {
                DesligarAlvoVida();
                armaLigada = arma;
                if (armaLigada != null) armaLigada.Acertou += AoAcertarAlvo;
            }

            if (alvoVida != null && alvoVida.Vida != null && !alvoVida.Vida.Vivo && !morteAlvoRegistrada)
            {
                morteAlvoRegistrada = true;
                double limite = Time.timeAsDouble + 0.7f;
                if (esconderAlvoEm > limite) esconderAlvoEm = limite;
            }

            // M3-02: divide a faixa com o fôlego, que tem prioridade (embaixo d'água o ar importa mais).
            bool mostrar = alvoVida != null && alvoVida.Vida != null && Time.timeAsDouble < esconderAlvoEm && !OxigenioVisivel;
            if (placaAlvoVida != null && placaAlvoVida.gameObject.activeSelf != mostrar)
            {
                placaAlvoVida.gameObject.SetActive(mostrar);
                if (!mostrar)
                {
                    alvoVida = null;
                    alvoIdentificado = null;
                    fracaoAlvoExibida = -1f;
                }
            }

            if (mostrar)
            {
                float fracaoAlvo = Mathf.Clamp01(alvoVida.Vida.Atual / Mathf.Max(1f, alvoVida.Vida.Maximo));
                if (fracaoAlvoExibida < 0f)
                {
                    fracaoAlvoExibida = fracaoAlvo;
                    AplicarLarguraBarraAlvo(fracaoAlvoExibida);
                }
                else if (Mathf.Abs(fracaoAlvoExibida - fracaoAlvo) > 0.0005f)
                {
                    fracaoAlvoExibida = Mathf.Lerp(fracaoAlvoExibida, fracaoAlvo, 1f - Mathf.Exp(-14f * Time.unscaledDeltaTime));
                    if (Mathf.Abs(fracaoAlvoExibida - fracaoAlvo) < 0.0005f) fracaoAlvoExibida = fracaoAlvo;
                    AplicarLarguraBarraAlvo(fracaoAlvoExibida);
                }
            }

            // Reutiliza o botão e a barra de carga existentes; nenhuma ação nova na tela.
            string chave = arma != null && arma.Canhao != null ? "combate.atirar" : ferramentas == null ? "hud.gancho" :
                ferramentas.Acao == AcaoPrincipal.Distancia ? "combate.mirar" :
                ferramentas.Acao == AcaoPrincipal.Sinalizador ? "combate.sinalizar" :
                ferramentas.Acao == AcaoPrincipal.CorpoACorpo ? "hud.atacar" :
                ferramentas.Acao == AcaoPrincipal.Vara ? "hud.pescar" : "hud.gancho";

            if (chaveCombateAnterior != chave)
            {
                chaveCombateAnterior = chave;
                rotuloCombateAnterior = Textos.T(chave);
            }
            if (rotuloPrincipal != null && rotuloPrincipal.text != rotuloCombateAnterior)
                rotuloPrincipal.text = rotuloCombateAnterior;

            if (arma != null && arma.Carga > 0f && carga != null)
            {
                if (!carga.enabled) carga.enabled = true;
                float larguraCarga = 140f * Mathf.Clamp01(arma.Carga);
                if (Mathf.Abs(carga.rectTransform.sizeDelta.x - larguraCarga) > 0.05f)
                    carga.rectTransform.sizeDelta = new Vector2(larguraCarga, 12f);
            }
        }

        private void AplicarLarguraBarraAlvo(float fracao)
        {
            preenchimentoAlvoVida.rectTransform.sizeDelta = new Vector2(LarguraBarraAlvo * fracao, 8f);
            bool visivel = fracao > 0.001f;
            if (preenchimentoAlvoVida.enabled != visivel) preenchimentoAlvoVida.enabled = visivel;
        }
    }
}

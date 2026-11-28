using Jogo.Core;
using Jogo.Mundo;
using UnityEngine;
using UnityEngine.UI;

namespace Jogo.UI
{
    /// <summary>
    /// Vinheta avermelhada nas bordas da tela ao levar dano (P7-02).
    /// Parte da classe parcial <see cref="HUD"/>: usa o sprite gerado em editor
    /// (<c>Assets/_Projeto/UI/Sprites/vinheta_dano.png</c> via <see cref="CatalogoEfeitos"/>),
    /// tingido com <see cref="TemaUI.Perigo"/>, e desativa o objeto quando transparente (0 chamadas de desenho).
    /// </summary>
    public partial class HUD
    {
        private const float LimiarDanoBruscoHud = 3f;

        private Image vinhetaDano;
        private bool vinhetaDanoCriada;
        private bool inscritoMensagemDano;
        private bool temVidaAnteriorDano;
        private float vidaAnteriorDano;
        private float intensidadeDano;
        private float pulsoContinuoDano;
        private float ultimoAlfaVinheta = -1f;
        private int ultimoQuadroMordidaHud = -1;
        private string avisoMordidaHud;
        private int versaoAvisoMordidaHud = -1;
        private Image telaReviver;
        private Partida partidaReviver;
        private float reviverRestante;

        private void AoReviver() => reviverRestante = Jogo.Combate.ConfiguracaoCombate.Atual != null
            ? Jogo.Combate.ConfiguracaoCombate.Atual.duracaoReviver : 1.5f;

        private void AtualizarReviver(Partida partida)
        {
            if (partidaReviver != partida)
            {
                if (partidaReviver != null) partidaReviver.Eventos.JogadorRevivido -= AoReviver;
                partidaReviver = partida;
                if (partidaReviver != null) partidaReviver.Eventos.JogadorRevivido += AoReviver;
            }
            if (telaReviver == null) return;
            bool mostrar = reviverRestante > 0f;
            if (telaReviver.gameObject.activeSelf != mostrar) telaReviver.gameObject.SetActive(mostrar);
            if (!mostrar) return;
            float duracao = Jogo.Combate.ConfiguracaoCombate.Atual != null ? Jogo.Combate.ConfiguracaoCombate.Atual.duracaoReviver : 1.5f;
            // Escurece imediatamente; sustenta a primeira metade e revela a cena na segunda.
            telaReviver.color = new Color(0f, 0f, 0f, Mathf.Clamp01(reviverRestante / Mathf.Max(0.01f, duracao * 0.5f)));
            reviverRestante = Mathf.Max(0f, reviverRestante - Time.unscaledDeltaTime);
        }

        private void OnDisable()
        {
            DesligarAlvoVida();
            if (partidaReviver != null) partidaReviver.Eventos.JogadorRevivido -= AoReviver;
            partidaReviver = null; reviverRestante = 0f;
            if (telaReviver != null) telaReviver.gameObject.SetActive(false);
            if (inscritoMensagemDano && partidaLigada != null)
            {
                partidaLigada.Mensagem -= AoReceberMensagemDano;
                inscritoMensagemDano = false;
            }
        }

        private void LateUpdate()
        {
            if (!vinhetaDanoCriada && canvasRaiz != null)
            {
                CriarVinhetaDano();
            }

            Partida partida = Partida.Instancia;
            AtualizarReviver(partida);
            if (partida != null && !inscritoMensagemDano)
            {
                if (partidaLigada == null) partidaLigada = partida;
                partidaLigada.Mensagem += AoReceberMensagemDano;
                inscritoMensagemDano = true;
            }

            if (vinhetaDano == null || vinhetaDano.sprite == null) return;

            float dt = Time.unscaledDeltaTime;
            DetectarQuedaDeVida(partida, dt);
            AtualizarVinhetaDano(dt);
        }

        private void CriarVinhetaDano()
        {
            vinhetaDanoCriada = true;
            RectTransform tela = Novo("Reviver", canvasRaiz.transform, Meio, Vector2.zero, Vector2.zero);
            Esticar(tela);
            telaReviver = tela.gameObject.AddComponent<Image>();
            telaReviver.raycastTarget = false;
            telaReviver.color = Color.black;
            tela.gameObject.SetActive(false);

            CatalogoEfeitos catalogo = CatalogoEfeitos.Atual;
            Sprite sprite = catalogo != null ? catalogo.vinhetaDano : null;

            // Fica direto no Canvas raiz (fora da área segura) para cobrir toda a borda física da tela,
            // com Canvas próprio para que o fade não reconstrua a HUD estática nem a dinâmica.
            RectTransform rect = Novo("Vinheta dano", canvasRaiz.transform, Meio, Vector2.zero, Vector2.zero);
            Esticar(rect);
            rect.SetAsFirstSibling();

            Canvas canvasVinheta = rect.gameObject.AddComponent<Canvas>();
            canvasVinheta.overrideSorting = false;

            vinhetaDano = rect.gameObject.AddComponent<Image>();
            vinhetaDano.sprite = sprite;
            vinhetaDano.type = Image.Type.Simple;
            vinhetaDano.preserveAspect = false;
            vinhetaDano.raycastTarget = false;
            vinhetaDano.color = Transparencia(TemaUI.Perigo, 0f);
            rect.gameObject.SetActive(false);
        }

        private void AoReceberMensagemDano(string texto)
        {
            if (string.IsNullOrEmpty(texto)) return;
            if (versaoAvisoMordidaHud != Textos.Versao)
            {
                avisoMordidaHud = Textos.T("aviso.mordida");
                versaoAvisoMordidaHud = Textos.Versao;
            }

            if (texto == avisoMordidaHud && ultimoQuadroMordidaHud != Time.frameCount)
            {
                ultimoQuadroMordidaHud = Time.frameCount;
                intensidadeDano = Mathf.Max(intensidadeDano, 0.92f);
            }
        }

        private void DetectarQuedaDeVida(Partida partida, float dt)
        {
            if (partida == null || partida.Estado == null) return;

            float vidaAtual = partida.Estado.vida;
            if (!temVidaAnteriorDano)
            {
                vidaAnteriorDano = vidaAtual;
                temVidaAnteriorDano = true;
                return;
            }

            float queda = vidaAnteriorDano - vidaAtual;
            vidaAnteriorDano = vidaAtual;

            if (queda >= LimiarDanoBruscoHud)
            {
                if (ultimoQuadroMordidaHud != Time.frameCount)
                {
                    ultimoQuadroMordidaHud = Time.frameCount;
                    float forca = Mathf.Clamp(0.55f + queda / 35f, 0.6f, 0.95f);
                    intensidadeDano = Mathf.Max(intensidadeDano, forca);
                }
            }
            else if (queda > 0.0001f)
            {
                // Dano contínuo (fome ou sede zerada): pulso vermelho discreto na borda.
                pulsoContinuoDano = Mathf.MoveTowards(pulsoContinuoDano, 1f, dt * 3.5f);
            }
            else
            {
                pulsoContinuoDano = Mathf.MoveTowards(pulsoContinuoDano, 0f, dt * 2.2f);
            }
        }

        private Color ultimaCorVinheta;

        private void AtualizarVinhetaDano(float dt)
        {
            if (intensidadeDano > 0f)
            {
                intensidadeDano = Mathf.MoveTowards(intensidadeDano, 0f, dt * 1.45f);
            }

            float alfaGolpe = intensidadeDano > 0f ? Mathf.Pow(intensidadeDano, 1.35f) * 0.85f : 0f;
            float alfaContinuo = pulsoContinuoDano > 0f
                ? pulsoContinuoDano * (0.28f + 0.12f * (0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 5f)))
                : 0f;

            float alfa = Mathf.Clamp01(Mathf.Max(alfaGolpe, alfaContinuo));
            // M2-03: pulso nas bordas (fôlego < 25%, calor 3, subida de nível) quando não há dano mais forte.
            Color cor = TemaUI.Perigo;
            float alfaSensacao = Jogo.Efeitos.EstadoSensacaoTela.IntensidadeBordaDominante(out Color corSensacao);
            if (alfaSensacao > alfa)
            {
                alfa = Mathf.Clamp01(alfaSensacao);
                cor = corSensacao;
            }
            bool visivel = alfa > 0.002f;

            if (vinhetaDano.gameObject.activeSelf != visivel)
            {
                vinhetaDano.gameObject.SetActive(visivel);
            }
            if (!visivel)
            {
                ultimoAlfaVinheta = 0f;
                return;
            }

            if (Mathf.Abs(alfa - ultimoAlfaVinheta) > 0.002f || cor != ultimaCorVinheta)
            {
                ultimoAlfaVinheta = alfa;
                ultimaCorVinheta = cor;
                vinhetaDano.color = Transparencia(cor, alfa);
            }
        }
    }
}

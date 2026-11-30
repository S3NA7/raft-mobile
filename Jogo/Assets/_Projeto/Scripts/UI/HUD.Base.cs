using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Superficie = Jogo.UI.EstiloUI.Superficie;

namespace Jogo.UI
{
    /// <summary>Ajudantes de montagem da HUD: placas 9-slice, sombras, ícones, TMP e botões com mola.</summary>
    public partial class HUD
    {
        private static readonly Vector2 DeslocamentoSombra = new Vector2(0f, -6f);
        private static readonly Vector2 MargemSombra = new Vector2(12f, 10f);

        private RectTransform Novo(string nome, Transform pai, Vector2 ancora, Vector2 posicao, Vector2 tamanho)
        {
            var objeto = new GameObject(nome, typeof(RectTransform));
            var rect = (RectTransform)objeto.transform;
            rect.SetParent(pai, false);
            rect.anchorMin = ancora;
            rect.anchorMax = ancora;
            rect.pivot = Meio;
            rect.anchoredPosition = posicao;
            rect.sizeDelta = tamanho;
            return rect;
        }

        private static void Esticar(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }

        private static Color Transparencia(Color cor, float alfa) => new Color(cor.r, cor.g, cor.b, alfa);

        private Image Imagem(string nome, Transform pai, Vector2 ancora, Vector2 posicao, Vector2 tamanho,
            Sprite sprite, Color cor, bool recebeToque = false)
        {
            RectTransform rect = Novo(nome, pai, ancora, posicao, tamanho);
            var imagem = rect.gameObject.AddComponent<Image>();
            imagem.sprite = sprite;
            if (sprite != null && sprite.border != Vector4.zero) imagem.type = Image.Type.Sliced;
            imagem.color = cor;
            imagem.raycastTarget = recebeToque;
            return imagem;
        }

        private Image Placa(string nome, Transform pai, Vector2 ancora, Vector2 posicao, Vector2 tamanho,
            Superficie superficie, bool recebeToque = false, bool sombra = false)
        {
            RectTransform rectSombra = null;
            if (sombra)
            {
                RectTransform ret = Novo("Sombra " + nome, pai, ancora, posicao + DeslocamentoSombra, tamanho + MargemSombra);
                var imgSombra = ret.gameObject.AddComponent<Image>();
                EstiloUI.Aplicar(imgSombra, Superficie.Sombra);
                imgSombra.raycastTarget = false;
                rectSombra = ret;
            }

            RectTransform rect = Novo(nome, pai, ancora, posicao, tamanho);
            var imagem = rect.gameObject.AddComponent<Image>();
            EstiloUI.Aplicar(imagem, superficie);
            imagem.raycastTarget = recebeToque;

            if (rectSombra != null)
            {
                var acompanha = rect.gameObject.AddComponent<SombraAcompanhaUI>();
                acompanha.Configurar(rectSombra, MargemSombra);
            }
            return imagem;
        }

        private Image Icone(string nome, Transform pai, Vector2 ancora, Vector2 posicao, float tamanho,
            string icone, Color cor)
        {
            Image imagem = Imagem(nome, pai, ancora, posicao, Vector2.one * tamanho, EstiloUI.Icone(icone), cor);
            imagem.preserveAspect = true;
            return imagem;
        }

        private TextMeshProUGUI Texto(string nome, Transform pai, Vector2 ancora, Vector2 posicao, Vector2 tamanho,
            string conteudo, float tamanhoFonte, Color cor, bool negrito = true,
            TextAlignmentOptions alinhamento = TextAlignmentOptions.Center, bool contorno = true)
        {
            RectTransform rect = Novo(nome, pai, ancora, posicao, tamanho);
            var texto = rect.gameObject.AddComponent<TextMeshProUGUI>();
            EstiloUI.Tipografia(texto, negrito, contorno);
            texto.text = conteudo;
            texto.fontSize = tamanhoFonte;
            texto.color = cor;
            texto.alignment = alinhamento;
            texto.raycastTarget = false;
            texto.textWrappingMode = TextWrappingModes.Normal;
            texto.overflowMode = TextOverflowModes.Overflow;
            return texto;
        }

        private Image BotaoIcone(string nome, Transform pai, Vector2 ancora, Vector2 posicao, float tamanho,
            string icone, UnityAction acao, Superficie superficie)
        {
            bool sombra = superficie == Superficie.Madeira || superficie == Superficie.Latao || superficie == Superficie.Perigo;
            Image imagem = Placa(nome, pai, ancora, posicao, Vector2.one * tamanho, superficie, true, sombra);
            var botao = imagem.gameObject.AddComponent<BotaoUI>();
            botao.targetGraphic = imagem;
            botao.colors = EstiloUI.CoresBotao();
            if (acao != null) botao.onClick.AddListener(acao);
            imagem.gameObject.AddComponent<RespostaBotaoUI>();
            Icone("Icone", imagem.transform, Meio, Vector2.zero, tamanho * 0.56f, icone, CorConteudo(superficie));
            return imagem;
        }

        private Button BotaoTexto(string nome, Transform pai, Vector2 ancora, Vector2 posicao, Vector2 tamanho,
            string rotulo, UnityAction acao, Superficie superficie, float tamanhoFonte, bool sombra = true)
        {
            Image imagem = Placa(nome, pai, ancora, posicao, tamanho, superficie, true, sombra);
            var botao = imagem.gameObject.AddComponent<BotaoUI>();
            botao.targetGraphic = imagem;
            botao.colors = EstiloUI.CoresBotao();
            if (acao != null) botao.onClick.AddListener(acao);
            imagem.gameObject.AddComponent<RespostaBotaoUI>();
            Texto("Rotulo", imagem.transform, Meio, Vector2.zero, new Vector2(tamanho.x - 16f, tamanho.y),
                rotulo, tamanhoFonte, CorConteudo(superficie), true, TextAlignmentOptions.Center, superficie != Superficie.Latao);
            return botao;
        }

        /// <summary>Ícone e texto escuros sobre o latão (claro some no amarelo); claros sobre madeira e perigo.</summary>
        private static Color CorConteudo(Superficie superficie) =>
            superficie == Superficie.Latao ? TemaUI.TextoEscuro : TemaUI.TextoClaro;

        /// <summary>Troca a superfície de um botão de texto e acerta a cor e o contorno do rótulo junto.</summary>
        private static void PintarBotaoTexto(Image fundo, Superficie superficie)
        {
            EstiloUI.Aplicar(fundo, superficie);
            var rotulo = fundo.GetComponentInChildren<TextMeshProUGUI>(true);
            if (rotulo == null) return;
            EstiloUI.Tipografia(rotulo, true, superficie != Superficie.Latao);
            rotulo.color = CorConteudo(superficie);
        }

        private void BotaoFechar(Transform pai, UnityAction acao)
        {
            BotaoIcone("Fechar", pai, CimaDireita, new Vector2(-46f, -46f), 72f, "fechar", acao, Superficie.Madeira);
        }

        /// <summary>Cria um painel com sombra integrada e transição (deslizar + fade) no Canvas dinâmico.</summary>
        private TransicaoPainelUI CriarPainelBase(string nome, Vector2 ancora, Vector2 posicao, Vector2 tamanho,
            out RectTransform corpo)
        {
            RectTransform cont = Novo(nome, dinamico, ancora, posicao, tamanho);
            Image sombra = Imagem("Sombra", cont, Meio, Vector2.zero, Vector2.zero, EstiloUI.Sprite(Superficie.Sombra), Color.white);
            sombra.type = Image.Type.Sliced;
            Esticar(sombra.rectTransform);
            sombra.rectTransform.offsetMin = new Vector2(-10f, -14f);
            sombra.rectTransform.offsetMax = new Vector2(10f, 4f);

            Image fundo = Imagem("Fundo", cont, Meio, Vector2.zero, Vector2.zero, EstiloUI.Sprite(Superficie.Painel), Color.white, true);
            fundo.type = Image.Type.Sliced;
            Esticar(fundo.rectTransform);
            corpo = fundo.rectTransform;

            var transicao = cont.gameObject.AddComponent<TransicaoPainelUI>();
            transicao.Preparar();
            return transicao;
        }

        /// <summary>Finaliza na hora as animações dos painéis (útil nas capturas automáticas do fotógrafo).</summary>
        public void ConcluirTransicoes()
        {
            if (painelConstrucao != null) painelConstrucao.Concluir();
            if (painelMochila != null) painelMochila.Concluir();
            if (painelBau != null) painelBau.Concluir();
            if (painelMenu != null) painelMenu.Concluir();
            ConcluirTransicaoConfiguracoes();
            if (painelDiario != null) painelDiario.Concluir();
            if (painelFinal != null) painelFinal.Concluir();
            AtualizarBloqueio();
        }

        /// <summary>Área com rolagem (arrastar com o dedo). O conteúdo começa no canto de cima à esquerda.</summary>
        private void CriarRolagem(Transform pai, Vector2 posicao, Vector2 tamanho, bool vertical, out RectTransform conteudo)
        {
            RectTransform vista = Novo("Rolagem", pai, Meio, posicao, tamanho);
            vista.gameObject.AddComponent<RectMask2D>();
            var fundo = vista.gameObject.AddComponent<Image>();
            fundo.color = Color.clear; // recebe o arrastar do dedo

            conteudo = Novo("Conteudo", vista, CimaEsquerda, Vector2.zero, tamanho);
            conteudo.pivot = new Vector2(0f, 1f);
            conteudo.anchoredPosition = Vector2.zero;

            var rolagem = vista.gameObject.AddComponent<ScrollRect>();
            rolagem.content = conteudo;
            rolagem.viewport = vista;
            rolagem.horizontal = !vertical;
            rolagem.vertical = vertical;
            rolagem.movementType = ScrollRect.MovementType.Elastic;
            rolagem.scrollSensitivity = 30f;
        }

        /// <summary>Mantém a sombra irmã sincronizada se a placa mudar de tamanho ou visibilidade (sem Update).</summary>
        private sealed class SombraAcompanhaUI : UIBehaviour
        {
            private RectTransform sombra;
            private Vector2 margem;

            public void Configurar(RectTransform sombraAlvo, Vector2 margemExtra)
            {
                sombra = sombraAlvo;
                margem = margemExtra;
                SincronizarTamanho();
            }

            protected override void OnRectTransformDimensionsChange() => SincronizarTamanho();

            protected override void OnEnable()
            {
                base.OnEnable();
                if (sombra != null) sombra.gameObject.SetActive(true);
            }

            protected override void OnDisable()
            {
                base.OnDisable();
                if (sombra != null) sombra.gameObject.SetActive(false);
            }

            protected override void OnDestroy()
            {
                base.OnDestroy();
                if (sombra != null) Destroy(sombra.gameObject);
            }

            private void SincronizarTamanho()
            {
                if (sombra == null) return;
                sombra.sizeDelta = ((RectTransform)transform).sizeDelta + margem;
            }
        }
    }
}

using System;
using System.Collections.Generic;
using Jogo.Audio;
using Jogo.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Superficie = Jogo.UI.EstiloUI.Superficie;

namespace Jogo.UI
{
    /// <summary>
    /// Painel de configurações (V1-05): três abas (Controles, Tela e Som), controles deslizantes e alternadores
    /// no estilo P6 (alvos de toque >= 88 px). Lê e escreve direto em <see cref="Configuracoes"/> e
    /// <see cref="SistemaAudio.Mudo"/>, aplicando na hora e voltando ao menu de pausa ao fechar.
    /// </summary>
    public partial class HUD
    {
        private enum AbaConfiguracoes { Controles = 0, Tela = 1, Som = 2 }
        private enum FormatoValorConfig { Decimal2, Porcentagem, Graus }

        private sealed class ItemDeslizanteConfig
        {
            public ControleDeslizanteUI controle;
            public TextMeshProUGUI textoValor;
            public FormatoValorConfig formato;
            public Func<float> ler;
            public Action<float> gravar;
        }

        private sealed class ItemAlternadorConfig
        {
            public Image fundoBotao;
            public TextMeshProUGUI textoBotao;
            public Func<bool> ler;
            public Action<bool> gravar;
        }

        private const float LarguraListaConfig = 1224f;
        private const float AlturaListaConfig = 464f;
        private const float LarguraCartaoConfig = 1192f;
        private const float AlturaCartaoConfig = 96f;
        private const float PassoLinhaConfig = 108f;

        private TransicaoPainelUI painelConfiguracoes;
        private readonly Image[] fundosAbasConfig = new Image[3];
        private readonly GameObject[] paginasConfig = new GameObject[3];
        private readonly float[] alturasPaginasConfig = new float[3];
        private RectTransform conteudoListaConfig;
        private readonly List<ItemDeslizanteConfig> deslizantesConfig = new List<ItemDeslizanteConfig>(8);
        private readonly List<ItemAlternadorConfig> alternadoresConfig = new List<ItemAlternadorConfig>(6);
        private AbaConfiguracoes abaConfigAtual = AbaConfiguracoes.Controles;
        private string textoLigadoConfig;
        private string textoDesligadoConfig;

        public bool ConfiguracoesAbertas => painelConfiguracoes != null && painelConfiguracoes.Aberto;

        partial void CriarPainelConfiguracoes()
        {
            // Tamanho, opacidade e modo canhoto dos controles (os botões já foram criados pela HUD).
            if (!raiz.TryGetComponent(out AjusteControles ajuste)) ajuste = raiz.gameObject.AddComponent<AjusteControles>();
            ajuste.Ligar();

            textoLigadoConfig = Textos.T("config.ligado");
            textoDesligadoConfig = Textos.T("config.desligado");

            painelConfiguracoes = CriarPainelBase("Configuracoes", Meio, new Vector2(0f, -8f),
                new Vector2(1340f, 820f), out RectTransform t);

            // Cabeçalho: Voltar ao menu de pausa, título e botão Fechar (todos com 88 px de altura).
            BotaoTexto("Voltar", t, CimaEsquerda, new Vector2(112f, -54f), new Vector2(184f, 88f),
                Textos.T("hud.voltar"), VoltarDeConfiguracoesParaMenu, Superficie.Madeira, 24f, false);

            Texto("Titulo", t, CimaMeio, new Vector2(0f, -54f), new Vector2(560f, 56f),
                Textos.T("config.titulo"), 38f, TemaUI.TextoClaro);

            BotaoIcone("Fechar", t, CimaDireita, new Vector2(-54f, -54f), 88f, "fechar",
                VoltarDeConfiguracoesParaMenu, Superficie.Madeira);

            // Três abas com 88 px de altura.
            fundosAbasConfig[0] = CriarBotaoAbaConfig(t, "Aba controles", -390f, Textos.T("config.controles"), AbaConfiguracoes.Controles);
            fundosAbasConfig[1] = CriarBotaoAbaConfig(t, "Aba tela", 0f, Textos.T("config.tela"), AbaConfiguracoes.Tela);
            fundosAbasConfig[2] = CriarBotaoAbaConfig(t, "Aba som", 390f, Textos.T("config.som"), AbaConfiguracoes.Som);

            // Pergaminho central com rolagem vertical para as opções da aba ativa.
            Image pergaminho = Placa("Pergaminho configuracoes", t, CimaMeio, new Vector2(0f, -456f),
                new Vector2(1260f, 488f), Superficie.Pergaminho);
            CriarRolagem(pergaminho.transform, Vector2.zero, new Vector2(LarguraListaConfig, AlturaListaConfig),
                true, out conteudoListaConfig);

            MontarAbaControles();
            MontarAbaTela();
            MontarAbaSom();

            // Rodapé: restaurar padrão (88 px de altura).
            BotaoTexto("Restaurar", t, BaixoMeio, new Vector2(0f, 58f), new Vector2(380f, 88f),
                Textos.T("config.restaurar"), RestaurarConfiguracoesPadrao, Superficie.Madeira, 24f);

            AplicarAbaConfiguracoes();
            SincronizarControlesConfiguracoes();
        }

        partial void FecharConfiguracoes()
        {
            GravarAoFechar();
            if (painelConfiguracoes != null) painelConfiguracoes.Mostrar(false);
        }

        /// <summary>Grava no aparelho ao sair do painel: fechar o jogo à força logo depois não perde a escolha.</summary>
        private void GravarAoFechar()
        {
            if (ConfiguracoesAbertas) Configuracoes.Gravar();
        }

        partial void ConfiguracoesPausam(ref bool pausa)
        {
            if (painelConfiguracoes != null && painelConfiguracoes.Visivel) pausa = true;
        }

        public void AbrirConfiguracoes()
        {
            if (painelConfiguracoes == null) return;
            FecharPaineis();
            painelConfiguracoes.Mostrar(true);
            AplicarAbaConfiguracoes();
            SincronizarControlesConfiguracoes();
            AtualizarBloqueio();
        }

        /// <summary>Finaliza na hora a transição do painel de configurações (útil para capturas).</summary>
        public void ConcluirTransicaoConfiguracoes()
        {
            if (painelConfiguracoes != null) painelConfiguracoes.Concluir();
        }

        private void VoltarDeConfiguracoesParaMenu()
        {
            GravarAoFechar();
            if (painelConfiguracoes != null) painelConfiguracoes.Mostrar(false);
            if (painelMenu != null) painelMenu.Mostrar(true);
            AtualizarBloqueio();
        }

        private Image CriarBotaoAbaConfig(Transform pai, string nome, float posX, string rotulo, AbaConfiguracoes aba)
        {
            Button botao = BotaoTexto(nome, pai, CimaMeio, new Vector2(posX, -154f), new Vector2(360f, 88f),
                rotulo, () => SelecionarAbaConfig(aba), Superficie.Madeira, 24f, false);
            return (Image)botao.targetGraphic;
        }

        private void SelecionarAbaConfig(AbaConfiguracoes aba)
        {
            if (abaConfigAtual == aba) return;
            abaConfigAtual = aba;
            AplicarAbaConfiguracoes();
        }

        private void AplicarAbaConfiguracoes()
        {
            int selecionada = (int)abaConfigAtual;
            for (int i = 0; i < fundosAbasConfig.Length; i++)
            {
                if (fundosAbasConfig[i] != null)
                    PintarBotaoTexto(fundosAbasConfig[i], i == selecionada ? Superficie.Latao : Superficie.Madeira);
                if (paginasConfig[i] != null)
                    paginasConfig[i].SetActive(i == selecionada);
            }
            if (conteudoListaConfig != null)
            {
                conteudoListaConfig.sizeDelta = new Vector2(LarguraListaConfig, alturasPaginasConfig[selecionada]);
                conteudoListaConfig.anchoredPosition = Vector2.zero;
            }
        }

        private RectTransform CriarPaginaConfig(string nome, int indiceAba, int totalLinhas)
        {
            float altura = Mathf.Max(AlturaListaConfig, totalLinhas * PassoLinhaConfig + 16f);
            alturasPaginasConfig[indiceAba] = altura;

            RectTransform pagina = Novo(nome, conteudoListaConfig, CimaEsquerda, Vector2.zero,
                new Vector2(LarguraListaConfig, altura));
            pagina.pivot = new Vector2(0f, 1f);
            paginasConfig[indiceAba] = pagina.gameObject;
            return pagina;
        }

        private void MontarAbaControles()
        {
            RectTransform p = CriarPaginaConfig("Pagina controles", (int)AbaConfiguracoes.Controles, 6);
            CriarLinhaDeslizante(p, 0, "Sensibilidade olhar", Textos.T("config.sensibilidade_olhar"),
                0.3f, 3f, 0.05f, FormatoValorConfig.Decimal2,
                () => Configuracoes.SensibilidadeOlhar, v => Configuracoes.SensibilidadeOlhar = v);
            CriarLinhaDeslizante(p, 1, "Sensibilidade mira", Textos.T("config.sensibilidade_mira"),
                0.3f, 3f, 0.05f, FormatoValorConfig.Decimal2,
                () => Configuracoes.SensibilidadeMira, v => Configuracoes.SensibilidadeMira = v);
            CriarLinhaAlternador(p, 2, "Inverter Y", Textos.T("config.inverter_y"),
                () => Configuracoes.InverterY, v => Configuracoes.InverterY = v);
            CriarLinhaDeslizante(p, 3, "Tamanho botoes", Textos.T("config.tamanho_botoes"),
                0.8f, 1.3f, 0.05f, FormatoValorConfig.Porcentagem,
                () => Configuracoes.TamanhoBotoes, v => Configuracoes.TamanhoBotoes = v);
            CriarLinhaDeslizante(p, 4, "Opacidade botoes", Textos.T("config.opacidade_botoes"),
                0.35f, 1f, 0.05f, FormatoValorConfig.Porcentagem,
                () => Configuracoes.OpacidadeBotoes, v => Configuracoes.OpacidadeBotoes = v);
            CriarLinhaAlternador(p, 5, "Modo canhoto", Textos.T("config.canhoto"),
                () => Configuracoes.Canhoto, v => Configuracoes.Canhoto = v);
        }

        private void MontarAbaTela()
        {
            RectTransform p = CriarPaginaConfig("Pagina tela", (int)AbaConfiguracoes.Tela, 3);
            CriarLinhaDeslizante(p, 0, "Campo visao", Textos.T("config.campo_visao"),
                65f, 85f, 1f, FormatoValorConfig.Graus,
                () => Configuracoes.CampoVisao, v => Configuracoes.CampoVisao = v);
            CriarLinhaAlternador(p, 1, "Balanco camera", Textos.T("config.balanco"),
                () => Configuracoes.BalancoCamera, v => Configuracoes.BalancoCamera = v);
            CriarLinhaAlternador(p, 2, "Tremida camera", Textos.T("config.tremida"),
                () => Configuracoes.TremidaCamera, v => Configuracoes.TremidaCamera = v);
        }

        private void MontarAbaSom()
        {
            RectTransform p = CriarPaginaConfig("Pagina som", (int)AbaConfiguracoes.Som, 3);
            CriarLinhaAlternador(p, 0, "Som ligado", Textos.T("config.som"),
                () => !SistemaAudio.Mudo, ligado => SistemaAudio.Mudo = !ligado);
            CriarLinhaDeslizante(p, 1, "Volume geral", Textos.T("config.volume_geral"),
                0f, 1f, 0.05f, FormatoValorConfig.Porcentagem,
                () => Configuracoes.VolumeGeral, v => Configuracoes.VolumeGeral = v);
            CriarLinhaDeslizante(p, 2, "Volume efeitos", Textos.T("config.volume_efeitos"),
                0f, 1f, 0.05f, FormatoValorConfig.Porcentagem,
                () => Configuracoes.VolumeEfeitos, v => Configuracoes.VolumeEfeitos = v);
        }

        private Image CriarCartaoLinhaConfig(Transform pai, string nome, int linha)
        {
            float y = -60f - linha * PassoLinhaConfig;
            return Placa("Linha " + nome, pai, CimaEsquerda,
                new Vector2(LarguraListaConfig * 0.5f, y),
                new Vector2(LarguraCartaoConfig, AlturaCartaoConfig), Superficie.Cartao);
        }

        private void CriarLinhaDeslizante(
            Transform pai,
            int linha,
            string nome,
            string rotulo,
            float minimo,
            float maximo,
            float passo,
            FormatoValorConfig formato,
            Func<float> ler,
            Action<float> gravar)
        {
            Image cartao = CriarCartaoLinhaConfig(pai, nome, linha);

            TextMeshProUGUI titulo = Texto("Rotulo", cartao.transform, new Vector2(0f, 0.5f),
                new Vector2(240f, 0f), new Vector2(430f, 64f), rotulo, 25f, TemaUI.TextoEscuro,
                true, TextAlignmentOptions.MidlineLeft, false);
            titulo.enableAutoSizing = true;
            titulo.fontSizeMin = 17f;
            titulo.fontSizeMax = 25f;
            titulo.overflowMode = TextOverflowModes.Ellipsis;

            TextMeshProUGUI valorTexto = Texto("Valor", cartao.transform, new Vector2(1f, 0.5f),
                new Vector2(-84f, 0f), new Vector2(128f, 60f), "", 26f, TemaUI.TextoEscuro,
                true, TextAlignmentOptions.MidlineRight, false);

            var item = new ItemDeslizanteConfig
            {
                textoValor = valorTexto,
                formato = formato,
                ler = ler,
                gravar = gravar,
            };

            ControleDeslizanteUI deslizante = ControleDeslizanteUI.Criar(
                "Deslizante " + nome,
                cartao.transform,
                new Vector2(0f, 0.5f),
                new Vector2(754f, 0f),
                540f,
                minimo,
                maximo,
                passo,
                ler(),
                v =>
                {
                    item.gravar(v);
                    EscreverValorConfig(item.textoValor, item.formato, v);
                });

            item.controle = deslizante;
            EscreverValorConfig(valorTexto, formato, deslizante.Valor);
            deslizantesConfig.Add(item);
        }

        private void CriarLinhaAlternador(
            Transform pai,
            int linha,
            string nome,
            string rotulo,
            Func<bool> ler,
            Action<bool> gravar)
        {
            Image cartao = CriarCartaoLinhaConfig(pai, nome, linha);

            TextMeshProUGUI titulo = Texto("Rotulo", cartao.transform, new Vector2(0f, 0.5f),
                new Vector2(360f, 0f), new Vector2(670f, 64f), rotulo, 25f, TemaUI.TextoEscuro,
                true, TextAlignmentOptions.MidlineLeft, false);
            titulo.enableAutoSizing = true;
            titulo.fontSizeMin = 17f;
            titulo.fontSizeMax = 25f;
            titulo.overflowMode = TextOverflowModes.Ellipsis;

            var item = new ItemAlternadorConfig
            {
                ler = ler,
                gravar = gravar,
            };

            Button botao = BotaoTexto("Alternador " + nome, cartao.transform, new Vector2(1f, 0.5f),
                new Vector2(-148f, 0f), new Vector2(256f, 88f), textoDesligadoConfig, () =>
                {
                    bool novo = !item.ler();
                    item.gravar(novo);
                    AtualizarVisualAlternador(item, novo);
                }, Superficie.Madeira, 24f, false);

            item.fundoBotao = (Image)botao.targetGraphic;
            item.textoBotao = botao.GetComponentInChildren<TextMeshProUGUI>(true);
            AtualizarVisualAlternador(item, ler());
            alternadoresConfig.Add(item);
        }

        private void SincronizarControlesConfiguracoes()
        {
            for (int i = 0; i < deslizantesConfig.Count; i++)
            {
                ItemDeslizanteConfig item = deslizantesConfig[i];
                float valor = item.ler();
                item.controle.DefinirSemAvisar(valor);
                EscreverValorConfig(item.textoValor, item.formato, item.controle.Valor);
            }
            for (int i = 0; i < alternadoresConfig.Count; i++)
            {
                ItemAlternadorConfig item = alternadoresConfig[i];
                AtualizarVisualAlternador(item, item.ler());
            }
        }

        private void RestaurarConfiguracoesPadrao()
        {
            Configuracoes.RestaurarPadrao();
            SistemaAudio.Mudo = false;
            SincronizarControlesConfiguracoes();
        }

        private void AtualizarVisualAlternador(ItemAlternadorConfig item, bool ligado)
        {
            if (item.fundoBotao != null)
                PintarBotaoTexto(item.fundoBotao, ligado ? Superficie.Latao : Superficie.Madeira);
            if (item.textoBotao != null)
                item.textoBotao.text = ligado ? textoLigadoConfig : textoDesligadoConfig;
        }

        private static void EscreverValorConfig(TextMeshProUGUI texto, FormatoValorConfig formato, float valor)
        {
            if (texto == null) return;
            switch (formato)
            {
                case FormatoValorConfig.Decimal2:
                    texto.SetText("{0:2}", valor);
                    break;
                case FormatoValorConfig.Porcentagem:
                    texto.SetText("{0}%", Mathf.RoundToInt(valor * 100f));
                    break;
                case FormatoValorConfig.Graus:
                    texto.SetText("{0}\u00b0", Mathf.RoundToInt(valor));
                    break;
            }
        }
    }
}

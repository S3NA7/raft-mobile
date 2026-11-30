using System.Collections.Generic;
using Jogo.Construcao;
using Jogo.Core;
using Jogo.Itens;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Superficie = Jogo.UI.EstiloUI.Superficie;

namespace Jogo.UI
{
    /// <summary>
    /// Painel de construção 3D (V1-02): três modos (Construir, Remover e Pintar), cartões roláveis em pergaminho
    /// (fundação, peças 3D e estações), até 3 custos com ícone (usando mochila + baús próximos), botão girar
    /// contextual, paleta de cores e motivo curto perto do confirmar — tudo com 0 alocação por quadro.
    /// </summary>
    public partial class HUD
    {
        private sealed class CustoConstrucaoSlot
        {
            public GameObject raiz;
            public Image icone;
            public TextMeshProUGUI texto;
            public string ultimoId;
            public int ultimoTem = int.MinValue;
            public int ultimoPrecisa = int.MinValue;
        }

        private sealed class CartaoConstrucaoUI
        {
            public string id;
            public Image fundo;
            public bool selecionado;
        }

        private const int MaximoCustosConstrucao = 3;
        private const float LarguraAreaConstrucao = 664f;
        private const float AlturaAreaConstrucao = 114f;

        private readonly List<CartaoConstrucaoUI> cartoesConstrucaoLista = new List<CartaoConstrucaoUI>(40);
        private readonly Image[] abasModoConstrucao = new Image[3];
        private readonly RotuloAlternavelUI[] rotulosModoConstrucao = new RotuloAlternavelUI[3];
        private CustoConstrucaoSlot[] custosConstrucao;
        private Image[] botoesCorConstrucao;
        private GameObject blocoConstruir;
        private GameObject blocoRemover;
        private GameObject blocoPintar;
        private Button botaoGirarConstrucao;
        private TextMeshProUGUI rotuloGirarConstrucao;
        private TextMeshProUGUI rotuloConfirmarConstrucao;
        private TextMeshProUGUI textoMotivoConstrucao;

        private string textoAcaoConstruir;
        private string textoAcaoRemover;
        private string textoAcaoPintar;
        private string textoGirar90;
        private string textoGirar15;

        private ConstrutorJogador.ModoConstrutor ultimoModoPainelConstrucao;
        private bool modoPainelInicializado;
        private string ultimaOpcaoConstrucao;
        private int ultimaCorPintura = -1;
        private string ultimoMotivoConstrucao;
        private bool motivoConstrucaoInicializado;
        private bool ultimoPodeGirar;
        private bool podeGirarInicializado;
        private bool ultimoGirar15;
        private bool girarTextoInicializado;
        private bool construcaoSuja = true;

        private void CriarPainelConstrucao()
        {
            textoAcaoConstruir = Textos.T("hud.construir");
            textoAcaoRemover = Textos.T("construcao.remover");
            textoAcaoPintar = Textos.T("construcao.pintar");
            textoGirar90 = Textos.T("construcao.girar");
            textoGirar15 = Textos.T("construcao.girar_15");

            // Mantém 900x240 acima da barra de ferramentas e entre o joystick e os botões de ação (16:9 a 20:9).
            painelConstrucao = CriarPainelBase("Construcao", BaixoMeio, new Vector2(0f, 290f),
                new Vector2(900f, 240f), out RectTransform t);

            // Faixa superior esquerda: 3 modos + botão contextual "Girar 90°" / "Girar 15°".
            abasModoConstrucao[0] = CriarAbaModoConstrucao(t, "Aba construir", -356f, textoAcaoConstruir,
                ConstrutorJogador.ModoConstrutor.Construir);
            abasModoConstrucao[1] = CriarAbaModoConstrucao(t, "Aba remover", -190f, textoAcaoRemover,
                ConstrutorJogador.ModoConstrutor.Remover);
            abasModoConstrucao[2] = CriarAbaModoConstrucao(t, "Aba pintar", -24f, textoAcaoPintar,
                ConstrutorJogador.ModoConstrutor.Pintar);

            botaoGirarConstrucao = BotaoTexto("Girar", t, Meio, new Vector2(146f, 87f), new Vector2(164f, 50f),
                textoGirar90, () =>
                {
                    if (construtor != null) construtor.Girar();
                }, Superficie.Madeira, 19f, false);
            rotuloGirarConstrucao = botaoGirarConstrucao.GetComponentInChildren<TextMeshProUGUI>(true);
            botaoGirarConstrucao.gameObject.SetActive(false);

            // Área central esquerda (664x114): um bloco por modo.
            CriarBlocoConstruir(t);
            CriarBlocoRemover(t);
            CriarBlocoPintar(t);

            // Faixa inferior esquerda: até 3 custos com ícone (verde dá, vermelho falta).
            custosConstrucao = new CustoConstrucaoSlot[MaximoCustosConstrucao];
            for (int i = 0; i < MaximoCustosConstrucao; i++)
            {
                RectTransform bloco = Novo("Custo " + i, t, Meio,
                    new Vector2(-330f + i * 226f, -85f), new Vector2(212f, 40f));
                Image icone = Icone("Icone", bloco, new Vector2(0f, 0.5f), new Vector2(18f, 0f), 30f, "tabua", TemaUI.TextoClaro);
                TextMeshProUGUI texto = Texto("Texto", bloco, new Vector2(0f, 0.5f), new Vector2(124f, 0f),
                    new Vector2(170f, 36f), "", 21f, TemaUI.TextoClaro, true, TextAlignmentOptions.MidlineLeft, true);
                texto.overflowMode = TextOverflowModes.Ellipsis;
                custosConstrucao[i] = new CustoConstrucaoSlot { raiz = bloco.gameObject, icone = icone, texto = texto };
                bloco.gameObject.SetActive(false);
            }

            // Coluna direita: motivo curto (1 palavra), Confirmar (92 px) e Sair.
            textoMotivoConstrucao = Texto("Motivo", t, Meio, new Vector2(338f, 92f), new Vector2(196f, 36f),
                "", 21f, TemaUI.Perigo, true, TextAlignmentOptions.Center, true);
            textoMotivoConstrucao.enableAutoSizing = true;
            textoMotivoConstrucao.fontSizeMin = 15f;
            textoMotivoConstrucao.fontSizeMax = 21f;
            textoMotivoConstrucao.overflowMode = TextOverflowModes.Ellipsis;
            textoMotivoConstrucao.gameObject.SetActive(false);

            Button botaoConfirmar = BotaoTexto("Confirmar", t, Meio, new Vector2(338f, 22f), new Vector2(192f, 92f),
                textoAcaoConstruir, () =>
                {
                    if (construtor == null) return;
                    construtor.Confirmar();
                    construcaoSuja = true;
                    AtualizarConstrucao();
                }, Superficie.Latao, 23f);
            rotuloConfirmarConstrucao = botaoConfirmar.GetComponentInChildren<TextMeshProUGUI>(true);

            BotaoTexto("Sair", t, Meio, new Vector2(338f, -72f), new Vector2(192f, 68f),
                Textos.T("hud.sair"), AlternarConstrucao, Superficie.Perigo, 22f);

            AplicarModoConstrucaoVisual(ConstrutorJogador.ModoConstrutor.Construir);
        }

        private Image CriarAbaModoConstrucao(Transform pai, string nome, float posX, string rotulo,
            ConstrutorJogador.ModoConstrutor modo)
        {
            Button botao = BotaoTexto(nome, pai, Meio, new Vector2(posX, 87f), new Vector2(158f, 50f),
                rotulo, () => SelecionarModoConstrucao(modo), Superficie.Madeira, 19f, false);
            return (Image)botao.targetGraphic;
        }

        private void SelecionarModoConstrucao(ConstrutorJogador.ModoConstrutor modo)
        {
            if (construtor != null)
            {
                construtor.DefinirModo(modo);
                construcaoSuja = true;
                AtualizarConstrucao();
            }
            else
            {
                AplicarModoConstrucaoVisual(modo);
            }
        }

        private void CriarBlocoConstruir(Transform pai)
        {
            RectTransform area = Novo("Bloco construir", pai, Meio, new Vector2(-104f, -1f),
                new Vector2(LarguraAreaConstrucao, AlturaAreaConstrucao));
            blocoConstruir = area.gameObject;

            CriarRolagem(area, Vector2.zero, new Vector2(LarguraAreaConstrucao, AlturaAreaConstrucao),
                false, out RectTransform faixa);

            cartoesConstrucaoLista.Clear();
            var vistos = new HashSet<string>();
            float x = 0f;

            // 1) Fundação sempre primeiro.
            AdicionarCartaoConstrucao(faixa, vistos, "fundacao", Textos.T("construcao.fundacao"), ref x);

            // 2) Peças da construção 3D (BancoPecas.Todas).
            List<PecaDefinicao> pecas = BancoPecas.Todas;
            if (pecas != null)
            {
                for (int i = 0; i < pecas.Count; i++)
                {
                    PecaDefinicao peca = pecas[i];
                    if (peca == null || string.IsNullOrEmpty(peca.tipo)) continue;
                    string nome = !string.IsNullOrEmpty(peca.Nome) ? peca.Nome : Textos.T("peca." + peca.tipo);
                    AdicionarCartaoConstrucao(faixa, vistos, peca.tipo, nome, ref x);
                }
            }

            // 3) Estações que já existem em ConstrutorJogador.Opcoes (a "parede" antiga saiu; a peça é "meia_parede").
            OpcaoConstrucao[] opcoes = ConstrutorJogador.Opcoes;
            if (opcoes != null)
            {
                for (int i = 0; i < opcoes.Length; i++)
                {
                    OpcaoConstrucao op = opcoes[i];
                    if (string.IsNullOrEmpty(op.id) || op.id == "parede") continue;
                    AdicionarCartaoConstrucao(faixa, vistos, op.id, op.nome, ref x);
                }
            }

            // 4) Decorações livres (BancoDecoracoes.Todas).
            IReadOnlyList<DecoracaoDefinicao> decoracoes = BancoDecoracoes.Todas;
            if (decoracoes != null)
            {
                for (int i = 0; i < decoracoes.Count; i++)
                {
                    DecoracaoDefinicao deco = decoracoes[i];
                    if (deco == null || string.IsNullOrEmpty(deco.id)) continue;
                    AdicionarCartaoConstrucao(faixa, vistos, deco.id, deco.Nome, ref x);
                }
            }

            faixa.sizeDelta = new Vector2(Mathf.Max(LarguraAreaConstrucao, x + 8f), AlturaAreaConstrucao);
        }

        private void AdicionarCartaoConstrucao(Transform faixa, HashSet<string> vistos, string id, string nome, ref float x)
        {
            if (!vistos.Add(id)) return;
            CriarCartaoConstrucao(faixa, id, nome, new Vector2(x + 68f, -57f));
            x += 136f;
        }

        private void CriarCartaoConstrucao(Transform pai, string id, string nome, Vector2 posicao)
        {
            Image cartao = Placa("Cartao " + id, pai, CimaEsquerda, posicao, new Vector2(128f, 106f),
                Superficie.Cartao, true);
            var botao = cartao.gameObject.AddComponent<BotaoUI>();
            botao.targetGraphic = cartao;
            botao.colors = EstiloUI.CoresBotao();
            string idLocal = id;
            botao.onClick.AddListener(() =>
            {
                if (construtor == null) return;
                construtor.Escolher(idLocal);
                construcaoSuja = true;
                AtualizarConstrucao();
            });
            cartao.gameObject.AddComponent<RespostaBotaoUI>();

            Icone("Icone", cartao.transform, Meio, new Vector2(0f, 18f), 50f, id, TemaUI.TextoEscuro);
            TextMeshProUGUI texto = Texto("Nome", cartao.transform, Meio, new Vector2(0f, -32f), new Vector2(118f, 34f),
                nome, 18f, TemaUI.TextoEscuro, true, TextAlignmentOptions.Center, false);
            texto.enableAutoSizing = true;
            texto.fontSizeMin = 12f;
            texto.fontSizeMax = 18f;
            texto.overflowMode = TextOverflowModes.Ellipsis;

            cartoesConstrucaoLista.Add(new CartaoConstrucaoUI { id = id, fundo = cartao });
        }

        private void CriarBlocoRemover(Transform pai)
        {
            RectTransform area = Novo("Bloco remover", pai, Meio, new Vector2(-104f, -1f),
                new Vector2(LarguraAreaConstrucao, AlturaAreaConstrucao));
            blocoRemover = area.gameObject;

            Image placa = Placa("Explicacao remover", area, Meio, Vector2.zero,
                new Vector2(LarguraAreaConstrucao, 104f), Superficie.Pergaminho);
            TextMeshProUGUI dica = Texto("Texto remover", placa.transform, Meio, Vector2.zero,
                new Vector2(LarguraAreaConstrucao - 44f, 84f), Textos.T("construcao.dica_remover"),
                22f, TemaUI.TextoEscuro, true, TextAlignmentOptions.Center, false);
            dica.enableAutoSizing = true;
            dica.fontSizeMin = 15f;
            dica.fontSizeMax = 22f;
            dica.overflowMode = TextOverflowModes.Ellipsis;
        }

        private void CriarBlocoPintar(Transform pai)
        {
            RectTransform area = Novo("Bloco pintar", pai, Meio, new Vector2(-104f, -1f),
                new Vector2(LarguraAreaConstrucao, AlturaAreaConstrucao));
            blocoPintar = area.gameObject;

            int total = Mathf.Max(1, PaletaPintura.Quantidade);
            botoesCorConstrucao = new Image[total];
            const float espaco = 8f;
            float largura = (LarguraAreaConstrucao - (total - 1) * espaco) / total;
            float inicioX = -LarguraAreaConstrucao * 0.5f + largura * 0.5f;

            for (int i = 0; i < total; i++)
            {
                int indice = i;
                float posX = inicioX + i * (largura + espaco);
                Image fundo = Placa("Cor " + i, area, Meio, new Vector2(posX, 0f),
                    new Vector2(largura, 94f), Superficie.Slot, true);
                var botao = fundo.gameObject.AddComponent<BotaoUI>();
                botao.targetGraphic = fundo;
                botao.colors = EstiloUI.CoresBotao();
                botao.onClick.AddListener(() =>
                {
                    if (construtor != null)
                    {
                        construtor.DefinirCor(indice);
                        construcaoSuja = true;
                        AtualizarConstrucao();
                    }
                    else
                    {
                        AplicarCorPinturaVisual(indice);
                    }
                });
                fundo.gameObject.AddComponent<RespostaBotaoUI>();

                Image amostra = Placa("Amostra", fundo.transform, Meio, new Vector2(0f, 14f),
                    new Vector2(largura - 20f, 46f), Superficie.Preenchimento);
                amostra.color = PaletaPintura.Cor(i);

                TextMeshProUGUI rotulo = Texto("Nome", fundo.transform, Meio, new Vector2(0f, -26f),
                    new Vector2(largura - 8f, 26f), Textos.T("cor." + i),
                    14f, TemaUI.TextoClaro, true, TextAlignmentOptions.Center, true);
                rotulo.enableAutoSizing = true;
                rotulo.fontSizeMin = 10f;
                rotulo.fontSizeMax = 14f;
                rotulo.overflowMode = TextOverflowModes.Ellipsis;

                botoesCorConstrucao[i] = fundo;
            }
        }

        private void AtualizarConstrucao()
        {
            if (construtor == null || Partida.Instancia == null) return;

            ConstrutorJogador.ModoConstrutor modo = construtor.Modo;
            string opcao = construtor.Opcao;
            int cor = construtor.CorPintura;

            // Motivo do lugar inválido: só mexe no texto quando a referência da string mudar (0 B/quadro).
            string motivo = construtor.TextoMotivo;
            if (!motivoConstrucaoInicializado || !ReferenceEquals(motivo, ultimoMotivoConstrucao))
            {
                motivoConstrucaoInicializado = true;
                ultimoMotivoConstrucao = motivo;
                bool mostrarMotivo = !string.IsNullOrEmpty(motivo);
                if (textoMotivoConstrucao.gameObject.activeSelf != mostrarMotivo)
                    textoMotivoConstrucao.gameObject.SetActive(mostrarMotivo);
                if (mostrarMotivo) textoMotivoConstrucao.text = motivo;
            }

            // Botão contextual "Girar 90°" (ou "Girar 15°" para decorações) só aparece no modo Construir quando a opção gira.
            bool mostrarGirar = modo == ConstrutorJogador.ModoConstrutor.Construir && construtor.PodeGirar;
            bool mudouMostrarGirar = !podeGirarInicializado || mostrarGirar != ultimoPodeGirar;
            if (mudouMostrarGirar)
            {
                podeGirarInicializado = true;
                ultimoPodeGirar = mostrarGirar;
                botaoGirarConstrucao.gameObject.SetActive(mostrarGirar);
            }
            if (mostrarGirar && rotuloGirarConstrucao != null &&
                (!girarTextoInicializado || mudouMostrarGirar || !ReferenceEquals(opcao, ultimaOpcaoConstrucao)))
            {
                bool usarGirar15 = BancoDecoracoes.De(opcao) != null;
                if (!girarTextoInicializado || usarGirar15 != ultimoGirar15)
                {
                    girarTextoInicializado = true;
                    ultimoGirar15 = usarGirar15;
                    string alvo = usarGirar15 ? textoGirar15 : textoGirar90;
                    if (!ReferenceEquals(rotuloGirarConstrucao.text, alvo))
                        rotuloGirarConstrucao.text = alvo;
                }
            }

            bool mudouModo = !modoPainelInicializado || modo != ultimoModoPainelConstrucao;
            bool mudouOpcao = !ReferenceEquals(opcao, ultimaOpcaoConstrucao) && opcao != ultimaOpcaoConstrucao;
            bool mudouCor = cor != ultimaCorPintura;
            if (!mudouModo && !mudouOpcao && !mudouCor && !construcaoSuja) return;
            construcaoSuja = false;

            if (mudouModo) AplicarModoConstrucaoVisual(modo);

            if (mudouOpcao)
            {
                ultimaOpcaoConstrucao = opcao;
                for (int i = 0; i < cartoesConstrucaoLista.Count; i++)
                {
                    CartaoConstrucaoUI cartao = cartoesConstrucaoLista[i];
                    bool selecionado = cartao.id == opcao;
                    if (cartao.selecionado == selecionado) continue;
                    cartao.selecionado = selecionado;
                    EstiloUI.Aplicar(cartao.fundo, selecionado ? Superficie.CartaoSelecionado : Superficie.Cartao);
                }
            }

            if (mudouCor) AplicarCorPinturaVisual(cor);

            AtualizarCustosConstrucao(modo, opcao, cor, Partida.Instancia.Inventario);
        }

        private void AplicarModoConstrucaoVisual(ConstrutorJogador.ModoConstrutor modo)
        {
            modoPainelInicializado = true;
            ultimoModoPainelConstrucao = modo;

            int indice = (int)modo;
            for (int i = 0; i < abasModoConstrucao.Length; i++)
            {
                if (abasModoConstrucao[i] == null) continue;
                if (rotulosModoConstrucao[i] == null)
                    rotulosModoConstrucao[i] = new RotuloAlternavelUI(abasModoConstrucao[i].GetComponentInChildren<TextMeshProUGUI>(true));
                EstiloUI.Aplicar(abasModoConstrucao[i], i == indice ? Superficie.Latao : Superficie.Madeira);
                rotulosModoConstrucao[i].Mostrar(escuro: i == indice);
            }

            if (blocoConstruir != null) blocoConstruir.SetActive(modo == ConstrutorJogador.ModoConstrutor.Construir);
            if (blocoRemover != null) blocoRemover.SetActive(modo == ConstrutorJogador.ModoConstrutor.Remover);
            if (blocoPintar != null) blocoPintar.SetActive(modo == ConstrutorJogador.ModoConstrutor.Pintar);

            if (rotuloConfirmarConstrucao != null)
            {
                string alvo = modo == ConstrutorJogador.ModoConstrutor.Remover ? textoAcaoRemover
                    : modo == ConstrutorJogador.ModoConstrutor.Pintar ? textoAcaoPintar
                    : textoAcaoConstruir;
                if (!ReferenceEquals(rotuloConfirmarConstrucao.text, alvo))
                    rotuloConfirmarConstrucao.text = alvo;
            }
        }

        private void AplicarCorPinturaVisual(int cor)
        {
            ultimaCorPintura = cor;
            if (botoesCorConstrucao == null) return;
            for (int i = 0; i < botoesCorConstrucao.Length; i++)
            {
                if (botoesCorConstrucao[i] != null)
                    EstiloUI.Aplicar(botoesCorConstrucao[i], i == cor ? Superficie.SlotSelecionado : Superficie.Slot);
            }
        }

        private void AtualizarCustosConstrucao(ConstrutorJogador.ModoConstrutor modo, string opcao, int cor, Inventario inv)
        {
            if (custosConstrucao == null) return;
            int usados = 0;

            if (modo == ConstrutorJogador.ModoConstrutor.Construir)
            {
                Ingrediente[] custos = construtor.CustoDe(opcao);
                if (custos != null)
                {
                    int limite = custos.Length < MaximoCustosConstrucao ? custos.Length : MaximoCustosConstrucao;
                    for (int i = 0; i < limite; i++)
                    {
                        Ingrediente ing = custos[i];
                        if (string.IsNullOrEmpty(ing.id) || ing.quantidade <= 0) continue;
                        AtualizarSlotCusto(custosConstrucao[usados++], ing.id, inv.QuantidadeComBaus(ing.id), ing.quantidade);
                    }
                }
            }
            else if (modo == ConstrutorJogador.ModoConstrutor.Pintar)
            {
                string idTinta = PaletaPintura.IdTinta(cor);
                if (!string.IsNullOrEmpty(idTinta))
                    AtualizarSlotCusto(custosConstrucao[usados++], idTinta, inv.QuantidadeComBaus(idTinta), 1);
            }

            for (int i = usados; i < custosConstrucao.Length; i++)
            {
                if (custosConstrucao[i].raiz.activeSelf) custosConstrucao[i].raiz.SetActive(false);
            }
        }

        private static void AtualizarSlotCusto(CustoConstrucaoSlot slot, string id, int tem, int precisa)
        {
            if (!slot.raiz.activeSelf) slot.raiz.SetActive(true);
            if (slot.ultimoId != id)
            {
                slot.ultimoId = id;
                slot.ultimoTem = int.MinValue;
                slot.icone.sprite = EstiloUI.Icone(id);
            }
            if (slot.ultimoTem == tem && slot.ultimoPrecisa == precisa) return;
            slot.ultimoTem = tem;
            slot.ultimoPrecisa = precisa;
            // M3-05: "precisa (tem)", verde quando dá e vermelho quando falta.
            slot.texto.SetText("<b>{0}</b> <size=72%>({1})</size>", precisa, tem);
            Color cor = tem >= precisa ? TemaUI.DisponivelClaro : TemaUI.Perigo;
            slot.texto.color = cor;
            slot.icone.color = cor;
        }
    }
}

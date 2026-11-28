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
    /// <summary>Painel de construção: cartões roláveis em pergaminho, custos com ícone e ação em latão.</summary>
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

        private readonly Dictionary<string, Image> cartoesConstrucao = new Dictionary<string, Image>();
        private CustoConstrucaoSlot[] custosConstrucao;
        private string ultimaOpcaoConstrucao;
        private bool construcaoSuja = true;

        private void CriarPainelConstrucao()
        {
            // Fica acima da barra de ferramentas e entre o joystick e os botões de ação.
            painelConstrucao = CriarPainelBase("Construcao", BaixoMeio, new Vector2(0f, 290f), new Vector2(900f, 240f), out RectTransform t);

            Texto("Titulo", t, CimaEsquerda, new Vector2(180f, -26f), new Vector2(320f, 36f),
                Textos.T("hud.construir"), 24f, TemaUI.Latao, true, TextAlignmentOptions.MidlineLeft, true);

            // Cartões em uma faixa que rola para os lados.
            CriarRolagem(t, new Vector2(-106f, 2f), new Vector2(644f, 134f), false, out RectTransform faixa);
            float x = 0f;
            foreach (OpcaoConstrucao opcao in ConstrutorJogador.Opcoes)
            {
                CriarCartaoConstrucao(faixa, opcao, new Vector2(x + 74f, -67f));
                x += 150f;
            }
            faixa.sizeDelta = new Vector2(x + 8f, 134f);

            // Até 2 custos com ícone do material e "precisa/tem" (vermelho quando falta).
            custosConstrucao = new CustoConstrucaoSlot[2];
            for (int i = 0; i < 2; i++)
            {
                RectTransform bloco = Novo("Custo " + i, t, BaixoEsquerda, new Vector2(118f + i * 210f, 30f), new Vector2(190f, 38f));
                Image icone = Icone("Icone", bloco, new Vector2(0f, 0.5f), new Vector2(20f, 0f), 30f, "tabua", TemaUI.TextoClaro);
                TextMeshProUGUI texto = Texto("Texto", bloco, new Vector2(0f, 0.5f), new Vector2(114f, 0f), new Vector2(144f, 36f),
                    "", 22f, TemaUI.TextoClaro, true, TextAlignmentOptions.MidlineLeft, true);
                custosConstrucao[i] = new CustoConstrucaoSlot { raiz = bloco.gameObject, icone = icone, texto = texto };
            }

            BotaoTexto("Confirmar", t, Meio, new Vector2(332f, 36f), new Vector2(188f, 82f), Textos.T("hud.construir"), () =>
            {
                if (construtor == null) return;
                construtor.Confirmar();
                construcaoSuja = true;
                AtualizarConstrucao();
            }, Superficie.Latao, 23f);

            BotaoTexto("Sair", t, Meio, new Vector2(332f, -54f), new Vector2(188f, 64f), Textos.T("hud.sair"),
                AlternarConstrucao, Superficie.Perigo, 22f);
        }

        private void CriarCartaoConstrucao(Transform pai, OpcaoConstrucao opcao, Vector2 posicao)
        {
            Image cartao = Placa("Cartao " + opcao.id, pai, CimaEsquerda, posicao, new Vector2(140f, 124f),
                Superficie.Cartao, true);
            var botao = cartao.gameObject.AddComponent<Button>();
            botao.targetGraphic = cartao;
            botao.colors = EstiloUI.CoresBotao();
            string id = opcao.id;
            botao.onClick.AddListener(() =>
            {
                if (construtor == null) return;
                construtor.Escolher(id);
                AtualizarConstrucao();
            });
            cartao.gameObject.AddComponent<RespostaBotaoUI>();

            Icone("Icone", cartao.transform, Meio, new Vector2(0f, 18f), 58f, opcao.id, TemaUI.TextoEscuro);
            Texto("Nome", cartao.transform, Meio, new Vector2(0f, -38f), new Vector2(130f, 32f),
                opcao.nome, 20f, TemaUI.TextoEscuro, true, TextAlignmentOptions.Center, false);
            cartoesConstrucao[opcao.id] = cartao;
        }

        private void AtualizarConstrucao()
        {
            if (construtor == null || Partida.Instancia == null) return;
            string opcao = construtor.Opcao;
            bool mudouOpcao = opcao != ultimaOpcaoConstrucao;
            if (!mudouOpcao && !construcaoSuja) return;
            construcaoSuja = false;

            if (mudouOpcao)
            {
                ultimaOpcaoConstrucao = opcao;
                foreach (KeyValuePair<string, Image> par in cartoesConstrucao)
                    EstiloUI.Aplicar(par.Value, par.Key == opcao ? Superficie.CartaoSelecionado : Superficie.Cartao);
            }

            Balanceamento b = Balanceamento.Atual;
            Inventario inv = Partida.Instancia.Inventario;
            if (opcao == "fundacao")
            {
                AtualizarSlotCusto(custosConstrucao[0], "tabua", inv.Quantidade("tabua"), b.fundacaoTabuas);
                AtualizarSlotCusto(custosConstrucao[1], "plastico", inv.Quantidade("plastico"), b.fundacaoPlasticos);
            }
            else if (opcao == "parede")
            {
                AtualizarSlotCusto(custosConstrucao[0], "tabua", inv.Quantidade("tabua"), b.paredeTabuas);
                AtualizarSlotCusto(custosConstrucao[1], "corda", inv.Quantidade("corda"), b.paredeCordas);
            }
            else
            {
                AtualizarSlotCusto(custosConstrucao[0], opcao, inv.Quantidade(opcao), 1);
                if (custosConstrucao[1].raiz.activeSelf) custosConstrucao[1].raiz.SetActive(false);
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

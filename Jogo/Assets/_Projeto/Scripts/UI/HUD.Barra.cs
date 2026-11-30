using Jogo.Core;
using Jogo.Itens;
using Jogo.Jogador;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Superficie = Jogo.UI.EstiloUI.Superficie;

namespace Jogo.UI
{
    /// <summary>
    /// Barra inferior (V1-03): 8 espaços fixos do inventário (0 a 7) + Construir + Âncora (quando existe) + Mochila.
    /// Atualizada por evento (EspacoMudou / Recarregado); no Update compara só ferramenta, âncora e modo construção (0 B).
    /// </summary>
    public partial class HUD
    {
        public const float TamanhoSlotBarra = 84f;
        public const float PassoSlotBarra = 90f;
        public const float AlturaBarra = 116f;
        private const float FolgaSeparadorBarra = 8f;
        private const float MargemHorizontalBarra = 24f;
        private const float LarguraDurabilidadeBarra = 60f;

        private sealed class SlotBarraUI
        {
            public Image fundo;
            public Image icone;
            public TextMeshProUGUI quantidade;
            public GameObject trilhoDurabilidade;
            public Image barraDurabilidade;
            public string ultimoId;
            public int ultimaQuantidade = int.MinValue;
            public float ultimaDurabilidade = -1f;
            public bool ultimoTemDurabilidade;
            public bool ultimoVazio;
            public bool ultimoSelecionado;
            public bool inicializado;
        }

        private readonly SlotBarraUI[] slotsBarra = new SlotBarraUI[Inventario.EspacosBarra];
        private Image separadorBarra;
        private int estadoAncoraBarra = -1;
        private string ultimaFerramenta;
        private bool ultimoModoConstrucao;
        private int espacoBarraPreferido = -1;
        private bool barraSincronizada;

        private void CriarBarraFerramentas()
        {
            fundoBarra = Placa("Barra de itens", raiz, BaixoMeio, new Vector2(0f, 90f),
                new Vector2(1016f, AlturaBarra), Superficie.Painel, false, true);
            barraFerramentas = fundoBarra.rectTransform;

            for (int i = 0; i < Inventario.EspacosBarra; i++)
            {
                slotsBarra[i] = CriarSlotBarra(i);
            }

            separadorBarra = Placa("Separador barra", barraFerramentas, Meio, Vector2.zero,
                new Vector2(2f, 66f), Superficie.Preenchimento, false);
            separadorBarra.color = Transparencia(TemaUI.Latao, 0.32f);

            slotConstruir = BotaoIcone("Construir", barraFerramentas, Meio, Vector2.zero,
                TamanhoSlotBarra, "martelo", AlternarConstrucao, Superficie.Slot);
            slotAncora = BotaoIcone("Ancora", barraFerramentas, Meio, Vector2.zero,
                TamanhoSlotBarra, "ancora", AlternarAncora, Superficie.Slot);
            iconeAncora = slotAncora.transform.Find("Icone").GetComponent<Image>();
            slotMochila = BotaoIcone("Mochila", barraFerramentas, Meio, Vector2.zero,
                TamanhoSlotBarra, "mochila", AlternarMochila, Superficie.Slot);
            // Reticências indicam o acesso ao restante dos itens, sem rótulo textual.
            slotMochila.transform.Find("Icone").gameObject.SetActive(false);
            Texto("Mais", slotMochila.transform, Meio, new Vector2(0f, 8f), new Vector2(74f, 58f),
                "\u2026", 44f, TemaUI.TextoClaro);

            ReposicionarBarra(false);
            dinamico.SetAsLastSibling();
        }

        private SlotBarraUI CriarSlotBarra(int indice)
        {
            Image fundo = Placa("Espaco " + indice, barraFerramentas, Meio, Vector2.zero,
                Vector2.one * TamanhoSlotBarra, Superficie.Slot, true);
            var botao = fundo.gameObject.AddComponent<BotaoUI>();
            botao.targetGraphic = fundo;
            botao.colors = EstiloUI.CoresBotao();
            int indiceLocal = indice;
            botao.onClick.AddListener(() => UsarEspacoBarra(indiceLocal));
            fundo.gameObject.AddComponent<RespostaBotaoUI>();

            Image icone = Imagem("Icone", fundo.transform, Meio, new Vector2(0f, 3f),
                Vector2.one * 48f, null, TemaUI.TextoClaro);
            icone.preserveAspect = true;
            icone.gameObject.SetActive(false);

            TextMeshProUGUI quantidade = Texto("Quantidade", fundo.transform, BaixoDireita,
                new Vector2(-6f, 15f), new Vector2(64f, 22f), "", 18f, TemaUI.TextoClaro,
                true, TextAlignmentOptions.MidlineRight, true);
            quantidade.gameObject.SetActive(false);

            Image trilho = Placa("Durabilidade trilho", fundo.transform, BaixoMeio,
                new Vector2(0f, 7f), new Vector2(LarguraDurabilidadeBarra + 4f, 7f), Superficie.Trilho);
            Image barra = Placa("Durabilidade", trilho.transform, new Vector2(0f, 0.5f),
                new Vector2(2f, 0f), new Vector2(LarguraDurabilidadeBarra, 3f), Superficie.Preenchimento);
            barra.rectTransform.pivot = new Vector2(0f, 0.5f);
            barra.color = TemaUI.DisponivelClaro;
            trilho.gameObject.SetActive(false);

            var slot = new SlotBarraUI
            {
                fundo = fundo,
                icone = icone,
                quantidade = quantidade,
                trilhoDurabilidade = trilho.gameObject,
                barraDurabilidade = barra,
            };
            AplicarVisualSlotBarra(slot, default, false, false);
            return slot;
        }

        private void ReposicionarBarra(bool temAncora)
        {
            int estado = temAncora ? 1 : 0;
            if (estado == estadoAncoraBarra) return;
            estadoAncoraBarra = estado;

            int total = Inventario.EspacosBarra + (temAncora ? 3 : 2);
            float larguraConteudo = (total - 1) * PassoSlotBarra + TamanhoSlotBarra + FolgaSeparadorBarra;
            float inicioX = -larguraConteudo * 0.5f + TamanhoSlotBarra * 0.5f;

            for (int i = 0; i < Inventario.EspacosBarra; i++)
            {
                slotsBarra[i].fundo.rectTransform.anchoredPosition = new Vector2(inicioX + i * PassoSlotBarra, 0f);
            }

            float xSeparador = inicioX + (Inventario.EspacosBarra - 1) * PassoSlotBarra
                + PassoSlotBarra * 0.5f + FolgaSeparadorBarra * 0.5f;
            if (separadorBarra != null)
                separadorBarra.rectTransform.anchoredPosition = new Vector2(xSeparador, 0f);

            float xFixos = inicioX + Inventario.EspacosBarra * PassoSlotBarra + FolgaSeparadorBarra;
            slotConstruir.rectTransform.anchoredPosition = new Vector2(xFixos, 0f);
            slotAncora.gameObject.SetActive(temAncora);
            slotAncora.rectTransform.anchoredPosition = new Vector2(temAncora ? xFixos + PassoSlotBarra : xFixos, 0f);
            slotMochila.rectTransform.anchoredPosition = new Vector2(xFixos + (temAncora ? PassoSlotBarra * 2f : PassoSlotBarra), 0f);
            barraFerramentas.sizeDelta = new Vector2(larguraConteudo + MargemHorizontalBarra, AlturaBarra);
        }

        private void UsarEspacoBarra(int indice)
        {
            if (Entrada.Bloqueado || indice < 0 || indice >= Inventario.EspacosBarra) return;
            Partida partida = Partida.Instancia;
            if (partida == null || partida.Inventario == null || partida.Inventario.Espacos == null) return;
            if (indice >= partida.Inventario.Espacos.Capacidade) return;

            EspacoItem espaco = partida.Inventario.Espacos.Espaco(indice);
            if (espaco.Vazio) return;
            ItemDefinicao item = BancoItens.Item(espaco.id);
            if (item == null) return;

            if (item.equipavel || item.categoria == CategoriaItem.Ferramenta)
            {
                if (ConstrucaoAberta) AlternarConstrucao();
                espacoBarraPreferido = indice;
                if (ferramentas != null) ferramentas.Selecionar(espaco.id);
                AtualizarDestaquesBarra(ferramentas != null ? ferramentas.Selecionada : espaco.id, ConstrucaoAberta);
                return;
            }
            if (item.Consumivel)
            {
                partida.UsarItem(espaco.id);
                return;
            }
            if (item.categoria == CategoriaItem.Estacao)
            {
                AbrirConstrucaoComItem(espaco.id);
            }
        }

        private void AbrirConstrucaoComItem(string id)
        {
            if (string.IsNullOrEmpty(id)) return;
            if (!ConstrucaoAberta)
            {
                FecharPaineis();
                painelConstrucao.Mostrar(true);
                if (construtor != null) construtor.Ativar(true);
            }
            if (construtor != null) construtor.Escolher(id);
            AtualizarConstrucao();
            AtualizarBloqueio();
        }

        private void AtualizarTodosSlotsBarra()
        {
            Partida partida = Partida.Instancia;
            RecipienteItens espacos = partida != null && partida.Inventario != null ? partida.Inventario.Espacos : null;
            barraSincronizada = espacos != null;
            string selecionada = ferramentas != null ? ferramentas.Selecionada : "gancho";
            int indiceSelecionado = IndiceBarraSelecionado(espacos, selecionada, ConstrucaoAberta);

            for (int i = 0; i < Inventario.EspacosBarra; i++)
            {
                EspacoItem espaco = espacos != null && i < espacos.Capacidade ? espacos.Espaco(i) : default;
                bool temDurabilidade = !espaco.Vazio && espacos != null && espacos.Regra(espaco.id).usos > 0;
                AplicarVisualSlotBarra(slotsBarra[i], espaco, temDurabilidade, i == indiceSelecionado);
            }
        }

        private void AtualizarSlotBarra(int indice)
        {
            if (indice < 0 || indice >= Inventario.EspacosBarra) return;
            Partida partida = Partida.Instancia;
            RecipienteItens espacos = partida != null && partida.Inventario != null ? partida.Inventario.Espacos : null;
            if (espacos == null || indice >= espacos.Capacidade) return;

            string selecionada = ferramentas != null ? ferramentas.Selecionada : "gancho";
            int indiceSelecionado = IndiceBarraSelecionado(espacos, selecionada, ConstrucaoAberta);
            EspacoItem espaco = espacos.Espaco(indice);
            bool temDurabilidade = !espaco.Vazio && espacos.Regra(espaco.id).usos > 0;
            AplicarVisualSlotBarra(slotsBarra[indice], espaco, temDurabilidade, indice == indiceSelecionado);

            // Se a ferramenta selecionada mudou de espaço dentro da barra, acerta o destaque do antigo.
            for (int i = 0; i < Inventario.EspacosBarra; i++)
            {
                if (i == indice) continue;
                bool sel = i == indiceSelecionado;
                if (slotsBarra[i].ultimoSelecionado != sel)
                {
                    EspacoItem outro = i < espacos.Capacidade ? espacos.Espaco(i) : default;
                    bool dur = !outro.Vazio && espacos.Regra(outro.id).usos > 0;
                    AplicarVisualSlotBarra(slotsBarra[i], outro, dur, sel);
                }
            }
        }

        private void AtualizarFerramentas()
        {
            Partida partidaBarra = Partida.Instancia;
            if (!barraSincronizada && partidaBarra != null && partidaBarra.Inventario != null)
                AtualizarTodosSlotsBarra();

            bool temAncora = partidaBarra != null && partidaBarra.Jangada != null && partidaBarra.Jangada.TemAncora;
            ReposicionarBarra(temAncora);

            string selecionada = ferramentas != null ? ferramentas.Selecionada : "gancho";
            if (ultimaFerramenta == selecionada && ultimoModoConstrucao == ConstrucaoAberta) return;
            ultimaFerramenta = selecionada;
            ultimoModoConstrucao = ConstrucaoAberta;

            AtualizarDestaquesBarra(selecionada, ConstrucaoAberta);
            EstiloUI.Aplicar(slotConstruir, ConstrucaoAberta ? Superficie.SlotSelecionado : Superficie.Slot);
            iconePrincipal.sprite = EstiloUI.Icone(selecionada);
            rotuloPrincipal.text = selecionada == "vara" ? Textos.T("hud.pescar")
                : selecionada == "lanca" ? Textos.T("hud.atacar")
                : Textos.T("hud.gancho");
        }

        private void AtualizarDestaquesBarra(string selecionada, bool modoConstrucao)
        {
            Partida partida = Partida.Instancia;
            RecipienteItens espacos = partida != null && partida.Inventario != null ? partida.Inventario.Espacos : null;
            int indiceSelecionado = IndiceBarraSelecionado(espacos, selecionada, modoConstrucao);
            for (int i = 0; i < Inventario.EspacosBarra; i++)
            {
                SlotBarraUI slot = slotsBarra[i];
                bool sel = i == indiceSelecionado;
                if (slot.inicializado && slot.ultimoSelecionado == sel) continue;
                slot.ultimoSelecionado = sel;
                AplicarFundoSlotBarra(slot.fundo, slot.ultimoVazio, sel);
            }
        }

        private int IndiceBarraSelecionado(RecipienteItens espacos, string selecionada, bool modoConstrucao)
        {
            if (modoConstrucao || espacos == null || string.IsNullOrEmpty(selecionada)) return -1;
            int limite = Mathf.Min(Inventario.EspacosBarra, espacos.Capacidade);
            if (espacoBarraPreferido >= 0 && espacoBarraPreferido < limite)
            {
                EspacoItem preferido = espacos.Espaco(espacoBarraPreferido);
                if (!preferido.Vazio && preferido.id == selecionada) return espacoBarraPreferido;
            }
            for (int i = 0; i < limite; i++)
            {
                EspacoItem e = espacos.Espaco(i);
                if (!e.Vazio && e.id == selecionada) return i;
            }
            return -1;
        }

        private static void AplicarVisualSlotBarra(SlotBarraUI slot, in EspacoItem espaco, bool temDurabilidade, bool selecionado)
        {
            bool vazio = espaco.Vazio;
            if (!slot.inicializado || slot.ultimoVazio != vazio || slot.ultimoSelecionado != selecionado)
            {
                slot.ultimoVazio = vazio;
                slot.ultimoSelecionado = selecionado;
                AplicarFundoSlotBarra(slot.fundo, vazio, selecionado);
            }

            if (vazio)
            {
                if (!slot.inicializado || slot.ultimoId != null)
                {
                    slot.ultimoId = null;
                    slot.ultimaQuantidade = 0;
                    slot.ultimaDurabilidade = -1f;
                    slot.ultimoTemDurabilidade = false;
                    slot.icone.gameObject.SetActive(false);
                    slot.quantidade.gameObject.SetActive(false);
                    slot.trilhoDurabilidade.SetActive(false);
                }
                slot.inicializado = true;
                return;
            }

            if (!slot.inicializado || slot.ultimoId != espaco.id)
            {
                slot.ultimoId = espaco.id;
                slot.icone.sprite = EstiloUI.Icone(espaco.id);
                if (!slot.icone.gameObject.activeSelf) slot.icone.gameObject.SetActive(true);
            }

            if (!slot.inicializado || slot.ultimaQuantidade != espaco.quantidade)
            {
                slot.ultimaQuantidade = espaco.quantidade;
                bool mostrarQtd = espaco.quantidade > 1;
                if (slot.quantidade.gameObject.activeSelf != mostrarQtd)
                    slot.quantidade.gameObject.SetActive(mostrarQtd);
                if (mostrarQtd) slot.quantidade.SetText("{0}", espaco.quantidade);
            }

            float dur = temDurabilidade ? Mathf.Clamp01(espaco.durabilidade) : -1f;
            if (!slot.inicializado || slot.ultimoTemDurabilidade != temDurabilidade || Mathf.Abs(slot.ultimaDurabilidade - dur) > 0.001f)
            {
                slot.ultimoTemDurabilidade = temDurabilidade;
                slot.ultimaDurabilidade = dur;
                if (slot.trilhoDurabilidade.activeSelf != temDurabilidade)
                    slot.trilhoDurabilidade.SetActive(temDurabilidade);
                if (temDurabilidade)
                {
                    slot.barraDurabilidade.rectTransform.sizeDelta = new Vector2(LarguraDurabilidadeBarra * dur, 3f);
                    slot.barraDurabilidade.enabled = dur > 0.001f;
                    slot.barraDurabilidade.color = dur < RegrasItens.AvisoDurabilidade ? TemaUI.Perigo : TemaUI.DisponivelClaro;
                }
            }

            slot.inicializado = true;
        }

        private static void AplicarFundoSlotBarra(Image fundo, bool vazio, bool selecionado)
        {
            EstiloUI.Aplicar(fundo, selecionado ? Superficie.SlotSelecionado : Superficie.Slot);
            if (vazio && !selecionado) fundo.color = Transparencia(Color.white, 0.52f);
        }
    }
}

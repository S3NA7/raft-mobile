using System.Collections.Generic;
using Jogo.Construcao;
using Jogo.Core;
using Jogo.Mundo;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace Jogo.Qualidade
{
    /// <summary>
    /// Menu de depuração (seção 7.9 do plano): só existe no APK de teste (JOGO_TESTE) e no editor,
    /// nunca no jogo final. Um botão "DEPURAR" no topo abre o painel com: dar itens, invencível,
    /// mudar a hora, ir até a ilha, ilha nova, tubarão atacar agora, forçar qualidade e mostrar fps.
    /// É ferramenta de teste: visual simples de propósito e textos fora da tabela de textos.
    /// Clima entra quando existir o ClimaControlador (C9).
    /// </summary>
    public class MenuDepuracao : MonoBehaviour
    {
        private static readonly string[] NomesQualidade = { "Automática", "Baixo", "Médio", "Alto" };

        private GameObject painel;
        private Font fonte;
        private Text textoInvencivel, textoQualidade, textoFps;
        private int modoQualidade; // 0 = automática; 1..3 = perfil fixo (Baixo, Médio, Alto)

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Criar()
        {
#if JOGO_TESTE || UNITY_EDITOR
            if (FindAnyObjectByType<MenuDepuracao>() != null) return;
            var objeto = new GameObject("MenuDepuracao");
            DontDestroyOnLoad(objeto);
            objeto.AddComponent<MenuDepuracao>();
#endif
        }

        private void Start()
        {
            fonte = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 999; // logo abaixo do medidor de fps
            var escala = gameObject.AddComponent<CanvasScaler>();
            escala.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            escala.referenceResolution = new Vector2(1920f, 1080f);
            escala.matchWidthOrHeight = 1f;
            gameObject.AddComponent<GraphicRaycaster>();

            Botao(transform, "DEPURAR", new Vector2(1f, 1f), new Vector2(-115f, -112f), new Vector2(170f, 46f), AlternarPainel);
            MontarPainel();
            painel.SetActive(false);
        }

        private void AlternarPainel()
        {
            painel.SetActive(!painel.activeSelf);
            // Com o painel aberto o jogo não recebe toques (nem um arrasto que já tinha começado).
            Jogador.Entrada.BloqueadoDepuracao = painel.activeSelf;
            if (painel.activeSelf) AtualizarRotulos(); // a Partida pode ser outra (Novo jogo)
        }

        private void OnDestroy() => Jogador.Entrada.BloqueadoDepuracao = false;

        private void MontarPainel()
        {
            painel = new GameObject("Painel", typeof(RectTransform), typeof(Image));
            painel.transform.SetParent(transform, false);
            var ret = (RectTransform)painel.transform;
            ret.anchorMin = ret.anchorMax = ret.pivot = new Vector2(0.5f, 0.5f);
            ret.sizeDelta = new Vector2(860f, 1000f);
            painel.GetComponent<Image>().color = new Color(0.05f, 0.07f, 0.1f, 0.92f);

            var acoes = new List<KeyValuePair<string, UnityAction>>
            {
                Par("Dar materiais", DarMateriais),
                Par("Dar ferramentas", () => Dar("vara", 1, "lanca", 1)),
                Par("Dar comida e água", () => Dar("copo_agua", 5, "peixe_assado", 5, "coco", 5)),
                Par("Invencível", AlternarInvencivel),
                Par("Hora: manhã", () => MudarHora(0.3f)),
                Par("Hora: meio-dia", () => MudarHora(0.5f)),
                Par("Hora: pôr do sol", () => MudarHora(0.74f)),
                Par("Hora: noite", () => MudarHora(0.02f)),
                Par("Ir até a ilha", IrAteIlha),
                Par("Ilha nova à frente", IlhaNova),
                Par("Tubarão atacar agora", TubaraoAtacar),
                Par("Qualidade", TrocarQualidade),
                Par("Mostrar fps", AlternarFps),
                // Expansão (E2, E4, E5, E7, E9): testar no celular sem jogar horas.
                Par("Subir 1 nível", SubirNivel),
                Par("Avião agora", () => { if (Jogo.Eventos.DiretorEncontros.Instancia != null) Jogo.Eventos.DiretorEncontros.Instancia.ForcarAviaoAgora(); }),
                Par("Dar sinalizador e kit", () => Dar("pistola_sinalizadora", 1, "cartucho", 3, "kit_reviver", 1)),
                Par("Ilha temática perto", () => { if (SistemaIlhas.Instancia != null) SistemaIlhas.Instancia.TrazerParaPerto(); }),
                Par("Navio pirata agora", () => { if (Jogo.Eventos.DiretorEncontros.Instancia != null) Jogo.Eventos.DiretorEncontros.Instancia.ForcarNavioAgora(); }),
                Par("Render navio", () => { if (Jogo.Eventos.DiretorEncontros.Instancia != null) Jogo.Eventos.DiretorEncontros.Instancia.RenderNavioAtivo(); }),
                Par("Final: farol + noite", () => { if (Jogo.Eventos.DiretorFinal.Instancia != null) Jogo.Eventos.DiretorFinal.Instancia.DepuracaoLigarFarol(); }),
                Par("Ver tela do resgate", () => { var hud = FindAnyObjectByType<Jogo.UI.HUD>(); if (hud != null) hud.AbrirTelaFinal(); }),
                Par("Fechar", AlternarPainel),
            };

            for (int i = 0; i < acoes.Count; i++)
            {
                int coluna = i % 2;
                int linha = i / 2;
                Vector2 posicao = new Vector2(-205f + coluna * 410f, 445f - linha * 70f);
                Text rotulo = Botao(painel.transform, acoes[i].Key, new Vector2(0.5f, 0.5f), posicao, new Vector2(390f, 60f), acoes[i].Value);
                if (acoes[i].Key == "Invencível") textoInvencivel = rotulo;
                if (acoes[i].Key == "Qualidade") textoQualidade = rotulo;
                if (acoes[i].Key == "Mostrar fps") textoFps = rotulo;
            }
            AtualizarRotulos();
        }

        private static KeyValuePair<string, UnityAction> Par(string rotulo, UnityAction acao) => new KeyValuePair<string, UnityAction>(rotulo, acao);

        // ---------- Ações ----------

        private static void SubirNivel()
        {
            Jogo.Progressao.SistemaProgressao p = Jogo.Progressao.SistemaProgressao.Instancia;
            if (p != null) p.GanharXP("depuracao", Mathf.Max(1, p.XPProximoNivel - p.XP));
        }

        private static void DarMateriais() => Dar("tabua", 30, "plastico", 30, "folha", 30, "corda", 15, "pedra", 10);

        private static void Dar(params object[] pares)
        {
            Partida partida = Partida.Instancia;
            if (partida == null) return;
            for (int i = 0; i + 1 < pares.Length; i += 2) partida.Dar((string)pares[i], (int)pares[i + 1]);
        }

        private void AlternarInvencivel()
        {
            Partida partida = Partida.Instancia;
            if (partida == null) return;
            partida.Invencivel = !partida.Invencivel;
            AtualizarRotulos();
        }

        private static void MudarHora(float hora)
        {
            Partida partida = Partida.Instancia;
            if (partida != null) partida.Estado.horaDoDia = hora;
        }

        private static void IrAteIlha()
        {
            Partida partida = Partida.Instancia;
            Ilha ilha = FindAnyObjectByType<Ilha>();
            if (partida == null || ilha == null) return;
            // Para a jangada a 35 m da ilha, do lado em que ela já estava.
            Vector3 deIlha = partida.Jangada.transform.position - ilha.transform.position;
            deIlha.y = 0f;
            if (deIlha.sqrMagnitude < 1f) deIlha = Vector3.back;
            Vector3 alvo = ilha.transform.position + deIlha.normalized * 35f;
            alvo.y = 0f;
            partida.Flutuacao.DefinirPosicao(alvo, partida.Jangada.transform.eulerAngles.y);
            // Quem está em cima da jangada vai junto; quem está nadando ou na ilha é posto numa fundação.
            if (!partida.Jogador.NaJangada && partida.Jangada.Dados.celulas.Count > 0)
            {
                CelulaJangada celula = partida.Jangada.Dados.celulas[0];
                Vector3 ponto = partida.Jangada.PosicaoMundo(new Vector2Int(celula.x, celula.z)) + partida.Jangada.transform.up * 0.15f;
                partida.Jogador.Teleportar(ponto, partida.Jogador.Yaw);
            }
            partida.Avisar("Depuração: perto da ilha");
        }

        private static void IlhaNova()
        {
            Partida partida = Partida.Instancia;
            Ilha ilha = FindAnyObjectByType<Ilha>();
            if (partida == null || ilha == null) return;
            partida.Estado.posicaoIlha = partida.PosicaoIlhaAFrente();
            partida.Estado.coletadosNaIlha.Clear();
            ilha.Posicionar(partida.Estado.posicaoIlha, partida.Estado.coletadosNaIlha);
        }

        private static void TubaraoAtacar()
        {
            Partida partida = Partida.Instancia;
            if (partida != null) partida.Estado.proximoAtaqueTubarao = partida.Estado.tempoDeJogo;
        }

        private void TrocarQualidade()
        {
            GerenciadorQualidade gerenciador = GerenciadorQualidade.Instancia;
            if (gerenciador == null) return;
            modoQualidade = (modoQualidade + 1) % NomesQualidade.Length;
            if (modoQualidade == 0) gerenciador.DefinirModo(true, QualitySettings.GetQualityLevel());
            else gerenciador.DefinirModo(false, modoQualidade - 1);
            AtualizarRotulos();
        }

        private void AlternarFps()
        {
            MedidorDesempenho.Visivel = !MedidorDesempenho.Visivel;
            AtualizarRotulos();
        }

        private void AtualizarRotulos()
        {
            Partida partida = Partida.Instancia;
            bool invencivel = partida != null && partida.Invencivel;
            if (textoInvencivel != null) textoInvencivel.text = "Invencível: " + (invencivel ? "SIM" : "não");
            if (textoQualidade != null) textoQualidade.text = "Qualidade: " + NomesQualidade[modoQualidade];
            if (textoFps != null)
            {
                textoFps.text = MedidorDesempenho.Existe
                    ? "Mostrar fps: " + (MedidorDesempenho.Visivel ? "sim" : "não")
                    : "fps: só no APK de teste";
            }
        }

        // ---------- Montagem ----------

        private Text Botao(Transform pai, string rotulo, Vector2 ancora, Vector2 posicao, Vector2 tamanho, UnityAction acao)
        {
            var objeto = new GameObject(rotulo, typeof(RectTransform), typeof(Image), typeof(Button));
            objeto.transform.SetParent(pai, false);
            var ret = (RectTransform)objeto.transform;
            ret.anchorMin = ret.anchorMax = ancora;
            ret.pivot = new Vector2(0.5f, ancora.y);
            ret.anchoredPosition = posicao;
            ret.sizeDelta = tamanho;
            objeto.GetComponent<Image>().color = new Color(0.2f, 0.26f, 0.32f, 0.95f);
            objeto.GetComponent<Button>().onClick.AddListener(acao);

            var objetoTexto = new GameObject("Texto", typeof(RectTransform), typeof(Text));
            objetoTexto.transform.SetParent(objeto.transform, false);
            var retTexto = (RectTransform)objetoTexto.transform;
            retTexto.anchorMin = Vector2.zero;
            retTexto.anchorMax = Vector2.one;
            retTexto.offsetMin = retTexto.offsetMax = Vector2.zero;
            var texto = objetoTexto.GetComponent<Text>();
            texto.font = fonte;
            texto.fontSize = 26;
            texto.alignment = TextAnchor.MiddleCenter;
            texto.color = Color.white;
            texto.raycastTarget = false;
            texto.text = rotulo;
            return texto;
        }
    }
}

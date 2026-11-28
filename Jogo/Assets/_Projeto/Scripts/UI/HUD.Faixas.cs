using System.Collections.Generic;
using Jogo.Combate;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Jogo.UI
{
    /// <summary>
    /// M3-02: faixas verticais exclusivas no topo central (dentro da AreaSegura), de cima para baixo, em unidades da tela
    /// de referência (1080 de altura): nada do topo se sobrepõe em 16:9, 20:9 ou 21:9. Quem divide uma faixa tem
    /// prioridade definida: o alerta de perigo esconde a faixa de nível; o fôlego esconde a vida do alvo.
    /// </summary>
    public partial class HUD
    {
        public const float FaixaBussolaY = -34f;  // bússola (48 de altura): -10 a -58
        public const float FaixaAlertaY = -106f;  // alerta de perigo (76) OU subida de nível (66): -68 a -144
        public const float FaixaAvisoY = -184f;   // avisos temporários (64): -152 a -216
        public const float FaixaBarraY = -250f;   // fôlego (44) OU vida do alvo (52): -224 a -276

        /// <summary>Só para o fotógrafo: acende junto tudo o que divide o topo, para provar que nada se sobrepõe.</summary>
        public static ModoFotoHUD ModoFoto { get; set; }

        private bool AlertaVisivel => faixaAlerta != null && faixaAlerta.gameObject.activeSelf;
        private bool OxigenioVisivel => placaOxigenio != null && placaOxigenio.gameObject.activeSelf;

        public void FotoMostrarAviso(string texto)
        {
            avisos.Clear();
            textoAviso.text = texto;
            tempoAviso = 600f;
        }

        public void FotoMostrarNivel(int nivel)
        {
            AoSubirNivel(nivel);
            tempoFaixaNivel = 600f;
        }

        public void FotoMostrarAlvo(AlvoCombate alvo)
        {
            if (alvo == null) return;
            AoAcertarAlvo(alvo);
            esconderAlvoEm = double.MaxValue;
        }

        public void FotoLimpar()
        {
            ModoFoto = ModoFotoHUD.Nenhum;
            tempoAviso = 0f;
            if (tempoFaixaNivel > 0f) tempoFaixaNivel = 0.01f;
            esconderAlvoEm = 0d;
        }

        public void FecharTodosOsPaineis()
        {
            FecharPaineis();
            AtualizarBloqueio();
        }

        /// <summary>
        /// Gráficos que pegam toque sem fazer nada com ele (roubam o toque da câmera e do joystick). Só valem:
        /// quem trata o toque (botão, arrasto, joystick, área de olhar) e os fundos de modal, que seguram o toque de propósito.
        /// </summary>
        public static List<string> ToquesIndevidos(Transform raiz)
        {
            var lista = new List<string>();
            foreach (Graphic grafico in raiz.GetComponentsInChildren<Graphic>(true))
            {
                if (!grafico.raycastTarget) continue;
                if (grafico.GetComponent<IEventSystemHandler>() != null) continue;
                if (grafico.name == "Bloqueio dos paineis" || grafico.name == "Fundo") continue;
                lista.Add(Caminho(grafico.transform, raiz));
            }
            return lista;
        }

        private static string Caminho(Transform t, Transform raiz)
        {
            string caminho = t.name;
            for (Transform p = t.parent; p != null && p != raiz; p = p.parent) caminho = p.name + "/" + caminho;
            return caminho;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void LimparModoFoto() => ModoFoto = ModoFotoHUD.Nenhum;
    }

    public enum ModoFotoHUD { Nenhum, Perigo, Combate }
}

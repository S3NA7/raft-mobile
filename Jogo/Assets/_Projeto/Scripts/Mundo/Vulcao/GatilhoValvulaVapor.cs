using Jogo.Audio;
using Jogo.Core;
using Jogo.Puzzles;
using UnityEngine;

namespace Jogo.Mundo.Vulcao
{
    /// <summary>
    /// Válvula de vapor da Ilha Vulcão (E12, puzzle "As válvulas"):
    /// estado 0 = aberta (vapor jorrando, ZonaCalor nível 3 e bloqueio ativos);
    /// estado 1 = fechada (gira a roda Valvula_Rosca em Z com recuo -0,05 m e desliga
    /// a ZonaCalor de vapor, o vapor visual e o bloqueio da rota).
    /// Zero alocação no Update; o Update só roda durante a animação de giro.
    /// </summary>
    [RequireComponent(typeof(InteragivelPuzzle))]
    public class GatilhoValvulaVapor : Gatilho, IAcionavelPuzzle
    {
        [Tooltip("Roda giratória Valvula_Rosca encaixada em (0, 0.86, 0.22) na Valvula.")]
        [SerializeField] private Transform rodaRosca;

        [Tooltip("ZonaCalor nível 3 gerada pelo jato de vapor desta válvula (desligada ao fechar).")]
        [SerializeField] private ZonaCalor zonaCalorVapor;

        [Tooltip("Raiz visual do jato de vapor animado na SaidaVapor (desligada ao fechar).")]
        [SerializeField] private GameObject visualVapor;

        [Tooltip("Colisor opcional do jato sob pressão que bloqueia a passagem até a válvula fechar.")]
        [SerializeField] private Collider colisorBloqueioVapor;

        [Tooltip("Ângulo total de giro da roda ao fechar (graus em Z local).")]
        [SerializeField] private float anguloFechamentoZ = 540f;

        [Tooltip("Recuo em Z local da roda ao rosquear para fechar (modelar_vulcao.py: -0,05 m).")]
        [SerializeField] private float recuoFechamentoZ = -0.05f;

        [SerializeField] private float duracaoGiro = 0.65f;
        [SerializeField] private string eventoAudio = "alavanca";
        [SerializeField] private string chaveAvisoFechada = "vulcao.valvula_fechada";

        private Vector3 posInicialRoda;
        private bool capturouPosRoda;
        private float tempoAnimacao;
        private float anguloOrigem;
        private float anguloDestino;
        private float recuoOrigem;
        private float recuoDestino;

        private string rotuloCache;
        private int versaoTextosCache = -1;

        protected override void Awake()
        {
            CapturarPosicaoRoda();
            base.Awake();
            enabled = false;
        }

        public bool Acionar(string itemNaMao = null)
        {
            if (Valor != 0) return false;
            Definir(1);
            return true;
        }

        public string RotuloSugerido()
        {
            if (rotuloCache == null || versaoTextosCache != Textos.Versao)
            {
                versaoTextosCache = Textos.Versao;
                rotuloCache = Textos.T("vulcao.fechar_valvula");
            }
            return rotuloCache;
        }

        protected override void AoMudarValor(int novoValor, bool silencioso)
        {
            CapturarPosicaoRoda();
            bool fechada = novoValor != 0;

            AplicarEstadoVapor(fechada);

            float alvoAngulo = fechada ? anguloFechamentoZ : 0f;
            float alvoRecuo = fechada ? recuoFechamentoZ : 0f;

            if (rodaRosca != null)
            {
                if (silencioso || duracaoGiro <= 0f)
                {
                    AplicarPoseRoda(alvoAngulo, alvoRecuo);
                    enabled = false;
                }
                else
                {
                    anguloOrigem = fechada ? 0f : anguloFechamentoZ;
                    anguloDestino = alvoAngulo;
                    recuoOrigem = fechada ? 0f : recuoFechamentoZ;
                    recuoDestino = alvoRecuo;
                    tempoAnimacao = 0f;
                    enabled = true;
                }
            }

            if (!silencioso)
            {
                if (!string.IsNullOrEmpty(eventoAudio))
                    SistemaAudio.Tocar(eventoAudio, transform.position);
                if (fechada && !string.IsNullOrEmpty(chaveAvisoFechada))
                    Partida.Instancia?.Avisar(Textos.T(chaveAvisoFechada));
            }
        }

        private void Update()
        {
            if (rodaRosca == null)
            {
                enabled = false;
                return;
            }

            tempoAnimacao += Time.deltaTime;
            float t = Mathf.Clamp01(tempoAnimacao / Mathf.Max(0.01f, duracaoGiro));
            float suave = t * t * (3f - 2f * t);
            AplicarPoseRoda(Mathf.Lerp(anguloOrigem, anguloDestino, suave), Mathf.Lerp(recuoOrigem, recuoDestino, suave));

            if (t >= 1f) enabled = false;
        }

        private void CapturarPosicaoRoda()
        {
            if (capturouPosRoda || rodaRosca == null) return;
            capturouPosRoda = true;
            posInicialRoda = rodaRosca.localPosition;
        }

        private void AplicarPoseRoda(float anguloZ, float recuoZ)
        {
            rodaRosca.localRotation = Quaternion.Euler(0f, 0f, anguloZ);
            rodaRosca.localPosition = new Vector3(posInicialRoda.x, posInicialRoda.y, posInicialRoda.z + recuoZ);
        }

        private void AplicarEstadoVapor(bool fechada)
        {
            bool vaporAtivo = !fechada;
            if (zonaCalorVapor != null)
                zonaCalorVapor.enabled = vaporAtivo;
            if (visualVapor != null)
                visualVapor.SetActive(vaporAtivo);
            if (colisorBloqueioVapor != null)
                colisorBloqueioVapor.enabled = vaporAtivo;
        }
    }
}

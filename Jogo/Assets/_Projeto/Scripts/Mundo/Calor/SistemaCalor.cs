using System;
using Jogo.Core;
using Jogo.Jogador;
using UnityEngine;

namespace Jogo.Mundo
{
    /// <summary>
    /// Calor (E4, GDD seção 9): a cada 0,25 s olha em que zonas o jogador está, pega o maior nível, aplica
    /// as proteções (sombra, chapéu, roupa térmica) e expõe o multiplicador de sede e o dano por segundo.
    /// A sede e o dano são aplicados pelo StatusJogador (ligado depois da E1b). Criado sozinho na cena
    /// que tem jogador; sem zonas, tudo fica no nível 0 e não custa nada.
    /// </summary>
    [DefaultExecutionOrder(-20)]
    public class SistemaCalor : MonoBehaviour
    {
        public static SistemaCalor Instancia { get; private set; }

        /// <summary>Nível de calor que vale para o jogador agora (0 a 3), já com sombra e chapéu.</summary>
        public static int NivelAtual => Instancia != null ? Instancia.nivel : 0;
        public static float MultiplicadorSede => Instancia != null ? Instancia.multiplicadorSede : 1f;
        public static float DanoPorSegundo => Instancia != null ? Instancia.danoPorSegundo : 0f;

        /// <summary>O calor está machucando agora (para a HUD só pulsar em vermelho com dano real).</summary>
        public static bool TomandoDano => DanoPorSegundo > 0f;

        /// <summary>O nível mudou (para o termômetro da HUD e o som de alerta).</summary>
        public static event Action<int> Mudou;

        /// <summary>Proteções vindas do equipamento (chapéu, roupa térmica). A sombra vem das zonas.</summary>
        public ProtecaoCalor ProtecaoEquipamento { get; set; }
        public const string IdRoupaTermica = "roupa_termica";

        private const float Intervalo = 0.25f;
        private CalorConfig config;
        private JogadorControle jogador;
        private float relogio;
        private int nivel;
        private float multiplicadorSede = 1f;
        private float danoPorSegundo;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Limpar()
        {
            Instancia = null;
            Mudou = null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void RegistrarCriacao()
        {
            // "Novo jogo" recarrega a cena: nasce de novo junto com a Partida (revisão do Antigravity).
            UnityEngine.SceneManagement.SceneManager.sceneLoaded -= AoCarregarCena;
            UnityEngine.SceneManagement.SceneManager.sceneLoaded += AoCarregarCena;
            CriarSePrecisar();
        }

        private static void AoCarregarCena(UnityEngine.SceneManagement.Scene cena, UnityEngine.SceneManagement.LoadSceneMode modo)
        {
            if (modo == UnityEngine.SceneManagement.LoadSceneMode.Single) CriarSePrecisar();
        }

        private static void CriarSePrecisar()
        {
            if (Instancia != null || FindAnyObjectByType<JogadorControle>() == null) return;
            new GameObject("Sistema de calor").AddComponent<SistemaCalor>();
        }

        private void Awake()
        {
            if (Instancia != null && Instancia != this)
            {
                Destroy(this);
                return;
            }
            Instancia = this;
            config = Resources.Load<CalorConfig>("CalorConfig");
            if (config == null) config = CalorConfig.Padrao;
        }

        private void OnDestroy()
        {
            if (Instancia == this) Instancia = null;
        }

        private void Update()
        {
            relogio -= Time.deltaTime;
            if (relogio > 0f) return;
            relogio = Intervalo;
            if (jogador == null && Partida.Instancia != null) jogador = Partida.Instancia.Jogador;
            if (jogador == null) return;

            Vector3 posicao = jogador.transform.position;
            float hora = Partida.Instancia != null ? Partida.Instancia.Estado.horaDoDia : 0.5f;
            int maior = 0;
            ProtecaoCalor protecao = ProtecaoEquipamento;
            // Roupa térmica (blueprint no cofre da Ilha Pirata): basta ter no inventário (sem slot de roupa ainda).
            Partida partidaCalor = Partida.Instancia;
            if (partidaCalor != null && partidaCalor.Inventario.Quantidade(IdRoupaTermica) > 0) protecao |= ProtecaoCalor.RoupaTermica;
            var zonas = ZonaCalor.Ativas;
            for (int i = 0; i < zonas.Count; i++)
            {
                ZonaCalor zona = zonas[i];
                if (!zona.Contem(posicao)) continue;
                if (zona.sombra) { protecao |= ProtecaoCalor.Sombra; continue; }
                int nivelZona = LogicaCalor.NivelDaZona(zona.nivel, zona.esquentaAoMeioDia, hora, config);
                if (nivelZona > maior) maior = nivelZona;
            }

            int efetivo = LogicaCalor.NivelEfetivo(maior, protecao);
            multiplicadorSede = LogicaCalor.MultiplicadorSede(maior, protecao, config);
            danoPorSegundo = LogicaCalor.DanoPorSegundo(maior, protecao, config);
            if (efetivo != nivel)
            {
                nivel = efetivo;
                Mudou?.Invoke(nivel);
            }
        }
    }
}

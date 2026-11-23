using Jogo.Audio;
using Jogo.Combate;
using Jogo.Core;
using Jogo.Mundo;
using UnityEngine;

namespace Jogo.Inimigos.Piratas
{
    /// <summary>
    /// Atirador no convés do navio tier 2 (E11, GDD 11.4): fica num ponto fixo atrás da amurada, levanta, MIRA
    /// com um brilho crescendo no cano (o aviso justo da seção 11.2), atira e se abaixa. Só leva tiro exposto
    /// (o colisor do corpo some abaixado). Quem decide é a <see cref="LogicaAtiradorPirata"/>; este componente só
    /// sobe/desce o corpo, gira para o jogador, acende o brilho e aplica o dano. Com Animator, usa os parâmetros
    /// opcionais "Mirando" (bool), "Atirar" (trigger) e "Morto" (bool); sem eles, o corpo só sobe e desce.
    /// O navio chama <see cref="AtualizarCombate"/> todo quadro (sem Update próprio).
    /// </summary>
    [RequireComponent(typeof(Vida))]
    public sealed class AtiradorPirata : MonoBehaviour, IDanificavel
    {
        private static readonly int ParamMirando = Animator.StringToHash("Mirando");
        private static readonly int ParamAtirar = Animator.StringToHash("Atirar");
        private static readonly int ParamMorto = Animator.StringToHash("Morto");

        [Tooltip("Corpo que sobe e desce (filho com o modelo do pirata).")]
        [SerializeField] private Transform corpo;
        [Tooltip("Ponto do cano da arma (de onde sai o brilho e o tiro).")]
        [SerializeField] private Transform cano;
        [Tooltip("Brilho emissivo do aviso (escala cresce enquanto mira).")]
        [SerializeField] private Transform brilhoAviso;
        [Tooltip("Colisor do corpo para levar tiro (ligado só quando exposto).")]
        [SerializeField] private Collider colisorCorpo;
        [Tooltip("Alvo da mira assistida (desligado abaixado, para a mira não travar atrás da amurada).")]
        [SerializeField] private AlvoCombate alvoMira;
        [SerializeField] private float alturaAbaixado = -0.9f;
        [SerializeField] private float vidaMaxima = 60f;
        [SerializeField] private float alcance = 70f;
        [SerializeField] private uint semente = 1u;

        /// <summary>Tiros disparados por todos os atiradores (estatística para a ProvaNavio).</summary>
        public static int TirosDisparados { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ZerarContagem() => TirosDisparados = 0;

        private LogicaAtiradorPirata logica;
        private ConfigAtirador config;
        private Vida vida;
        private Animator animador;
        private bool temMirando, temAtirar, temMorto;
        private Vector3 corpoLocalBase;
        private float alturaAtual;
        private float tempoMorto;
        private bool iniciado;

        public bool Vivo => iniciado ? logica.Vivo : true;
        public bool Exposto => iniciado && logica.Exposto;
        public Faccao Faccao => Faccao.Piratas;

        /// <summary>Para o editor montar o prefab sem SerializedObject.</summary>
        public void ConfigurarPrefab(Transform novoCorpo, Transform novoCano, Transform novoBrilho, Collider novoColisor, AlvoCombate novoAlvo, uint novaSemente)
        {
            corpo = novoCorpo; cano = novoCano; brilhoAviso = novoBrilho; colisorCorpo = novoColisor; alvoMira = novoAlvo; semente = novaSemente;
        }

        /// <summary>Depuração ("Render navio"): derruba o atirador mesmo abaixado.</summary>
        public void Matar()
        {
            if (!iniciado || !logica.Vivo) return;
            vida.Configurar(new EstadoVida(vidaMaxima, 0f, Faccao.Piratas));
            AoMorrer(default);
        }

        /// <summary>Começa vivo (ou já morto, vindo do save) com um atraso para os atiradores não sincronizarem.</summary>
        public void Iniciar(bool vivo, float atrasoInicial)
        {
            config = ConfigAtirador.Padrao;
            config.dano = Mathf.Max(1f, config.dano);
            logica = new LogicaAtiradorPirata(semente, atrasoInicial);
            if (vida == null) vida = GetComponent<Vida>();
            vida.Configurar(new EstadoVida(vidaMaxima, vivo ? vidaMaxima : 0f, Faccao.Piratas));
            vida.Morreu -= AoMorrer;
            vida.Morreu += AoMorrer;
            if (animador == null) animador = GetComponentInChildren<Animator>(true);
            if (animador != null)
            {
                foreach (AnimatorControllerParameter p in animador.parameters)
                {
                    if (p.nameHash == ParamMirando) temMirando = true;
                    else if (p.nameHash == ParamAtirar) temAtirar = true;
                    else if (p.nameHash == ParamMorto) temMorto = true;
                }
            }
            if (corpo != null) corpoLocalBase = corpo.localPosition;
            alturaAtual = alturaAbaixado;
            tempoMorto = 0f;
            iniciado = true;
            if (!vivo) { logica.Morrer(); AplicarMorto(1f); }
            AtualizarVisual(0f);
        }

        public void ReceberDano(in Dano dano)
        {
            if (!iniciado || !logica.Vivo || !logica.Exposto) return; // abaixado, a amurada protege
            vida.ReceberDano(dano);
        }

        private void AoMorrer(Dano dano)
        {
            if (!logica.Vivo) return;
            logica.Morrer();
            if (temMorto) animador.SetBool(ParamMorto, true);
            if (colisorCorpo != null) colisorCorpo.enabled = false;
            if (brilhoAviso != null) brilhoAviso.gameObject.SetActive(false);
            SistemaAudio.Tocar("pirata_morre", transform.position);
        }

        /// <summary>Chamado pelo NavioPirata todo quadro.</summary>
        public void AtualizarCombate(float dt, bool navioAtira, Transform jogador)
        {
            if (!iniciado) return;
            if (!logica.Vivo)
            {
                tempoMorto += dt;
                AplicarMorto(Mathf.Clamp01(tempoMorto / 0.8f));
                return;
            }

            float distancia = jogador != null ? Vector3.Distance(transform.position, jogador.position) : float.MaxValue;
            bool podeAtirar = navioAtira && jogador != null && distancia <= alcance;
            if (logica.Avancar(dt, podeAtirar, distancia, config, out bool acertou)) Disparar(jogador, acertou);

            // Gira o corpo (só em Y) para o jogador quando exposto.
            if (jogador != null && logica.Exposto && corpo != null)
            {
                Vector3 para = jogador.position - corpo.position;
                para.y = 0f;
                if (para.sqrMagnitude > 0.01f)
                    corpo.rotation = Quaternion.Slerp(corpo.rotation, Quaternion.LookRotation(para, transform.up), 1f - Mathf.Exp(-8f * dt));
            }
            AtualizarVisual(dt);
        }

        private void Disparar(Transform jogador, bool acertou)
        {
            TirosDisparados++;
            Vector3 boca = cano != null ? cano.position : transform.position + Vector3.up * 1.4f;
            if (temAtirar) animador.SetTrigger(ParamAtirar);
            SistemaAudio.Tocar("pirata_tiro", boca);
            Partida partida = Partida.Instancia;
            if (acertou && partida != null)
            {
                partida.DanoNoJogador(new Dano(config.dano, TipoDano.Perfuracao, Faccao.Piratas, "atirador"));
            }
            else if (jogador != null && Ondas.Instancia != null)
            {
                // Errou: respingo perto do jogador, para ele perceber que foi tiro.
                Vector3 perto = jogador.position + new Vector3(Mathf.Sin(Time.time * 7.3f), 0f, Mathf.Cos(Time.time * 5.1f)) * 1.6f;
                perto.y = Ondas.Instancia.AlturaEm(perto);
                Respingos.Em(perto, 0.35f);
            }
        }

        private void AtualizarVisual(float dt)
        {
            bool exposto = logica.Exposto;
            float alvo = exposto ? 0f : alturaAbaixado;
            float velocidade = Mathf.Abs(alturaAbaixado) / Mathf.Max(0.05f, Mathf.Min(config.levantar, config.abaixar));
            alturaAtual = dt > 0f ? Mathf.MoveTowards(alturaAtual, alvo, velocidade * dt) : alvo;
            if (corpo != null) corpo.localPosition = corpoLocalBase + Vector3.up * alturaAtual;
            if (colisorCorpo != null && colisorCorpo.enabled != exposto) colisorCorpo.enabled = exposto;
            if (alvoMira != null && alvoMira.enabled != exposto) alvoMira.enabled = exposto;
            if (temMirando) animador.SetBool(ParamMirando, logica.Fase == FaseAtirador.Mirando);

            if (brilhoAviso != null)
            {
                float progresso = logica.ProgressoMira(config);
                bool mostrar = progresso > 0f;
                if (brilhoAviso.gameObject.activeSelf != mostrar) brilhoAviso.gameObject.SetActive(mostrar);
                if (mostrar) brilhoAviso.localScale = Vector3.one * Mathf.Lerp(0.05f, 0.22f, progresso);
            }
        }

        private void AplicarMorto(float t)
        {
            // Tomba para trás e afunda atrás da amurada (sem animação de morte, também lê bem).
            if (corpo == null) return;
            corpo.localPosition = corpoLocalBase + Vector3.up * Mathf.Lerp(0f, alturaAbaixado * 1.3f, t);
            corpo.localRotation = Quaternion.Euler(Mathf.Lerp(0f, -80f, t), corpo.localEulerAngles.y, 0f);
            if (colisorCorpo != null && colisorCorpo.enabled) colisorCorpo.enabled = false;
            if (alvoMira != null && alvoMira.enabled) alvoMira.enabled = false;
            if (brilhoAviso != null && brilhoAviso.gameObject.activeSelf) brilhoAviso.gameObject.SetActive(false);
        }
    }
}

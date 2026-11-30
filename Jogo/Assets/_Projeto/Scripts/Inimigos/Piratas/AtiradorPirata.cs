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
        private static readonly int IdCorBase = Shader.PropertyToID("_CorBase");
        private static readonly int IdCorBrilho = Shader.PropertyToID("_CorBrilho");
        private static readonly int IdIntensidade = Shader.PropertyToID("_Intensidade");

        private static readonly Color CorNucleoInicio = new Color(1.00f, 0.72f, 0.22f, 1f);
        private static readonly Color CorNucleoPico = new Color(1.00f, 0.97f, 0.78f, 1f);
        private static readonly Color CorBrilhoInicio = new Color(1.00f, 0.94f, 0.74f, 1f);
        private static readonly Color CorFaiscaInicio = new Color(1.00f, 0.44f, 0.08f, 1f);
        private static readonly Color CorFaiscaPico = new Color(1.00f, 0.88f, 0.30f, 1f);

        private const float InicioPicoAntesDoTiro = 0.78f;
        private const float PlenoPicoAntesDoTiro = 0.58f;
        private const float DuracaoFlashTiro = 0.11f;

        [Tooltip("Corpo que sobe e desce (filho com o modelo do pirata).")]
        [SerializeField] private Transform corpo;
        [Tooltip("Ponto do cano da arma (de onde sai o brilho e o tiro).")]
        [SerializeField] private Transform cano;
        [Tooltip("Brilho emissivo do aviso (núcleo que amplia 0,6–0,8 s antes do tiro).")]
        [SerializeField] private Transform brilhoAviso;
        [Tooltip("Estrela/faísca cruzada filha do brilho (gira e amplia no pico antes do tiro).")]
        [SerializeField] private Transform faiscaAviso;
        [SerializeField] private Renderer desenhoNucleo;
        [SerializeField] private Renderer desenhoFaisca;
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
        private MaterialPropertyBlock blocoBrilho;
        private bool temMirando, temAtirar, temMorto;
        private Vector3 corpoLocalBase;
        private float alturaAtual;
        private float tempoMorto;
        private float anguloFaisca;
        private float tempoFlashTiro;
        private bool iniciado;

        public bool Vivo => iniciado ? logica.Vivo : true;
        public bool Exposto => iniciado && logica.Exposto;
        public Faccao Faccao => Faccao.Piratas;

        /// <summary>Para o editor montar o prefab sem SerializedObject.</summary>
        public void ConfigurarPrefab(Transform novoCorpo, Transform novoCano, Transform novoBrilho, Collider novoColisor, AlvoCombate novoAlvo, uint novaSemente)
        {
            corpo = novoCorpo; cano = novoCano; brilhoAviso = novoBrilho; colisorCorpo = novoColisor; alvoMira = novoAlvo; semente = novaSemente;
        }

        /// <summary>Editor (M2-02): estrela/faísca e renderizadores do brilho no cano.</summary>
        public void ConfigurarFaisca(Transform novaFaisca, Renderer novoNucleo, Renderer novoDesenhoFaisca)
        {
            faiscaAviso = novaFaisca;
            desenhoNucleo = novoNucleo;
            desenhoFaisca = novoDesenhoFaisca;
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
            if (blocoBrilho == null) blocoBrilho = new MaterialPropertyBlock();
            if (faiscaAviso == null && brilhoAviso != null) faiscaAviso = brilhoAviso.Find("FaiscaCano");
            if (desenhoFaisca == null && faiscaAviso != null) desenhoFaisca = faiscaAviso.GetComponentInChildren<Renderer>(true);
            if (desenhoNucleo == null && brilhoAviso != null)
            {
                Renderer[] rs = brilhoAviso.GetComponentsInChildren<Renderer>(true);
                for (int i = 0; i < rs.Length; i++)
                {
                    if (rs[i] != null && rs[i] != desenhoFaisca)
                    {
                        desenhoNucleo = rs[i];
                        break;
                    }
                }
            }
            if (corpo != null) corpoLocalBase = corpo.localPosition;
            alturaAtual = alturaAbaixado;
            tempoMorto = 0f;
            anguloFaisca = 0f;
            tempoFlashTiro = 0f;
            iniciado = true;
            if (!vivo) { logica.Morrer(); AplicarMorto(1f); }
            AtualizarVisual(0f, 35f, null);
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
            tempoFlashTiro = 0f;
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
            AtualizarVisual(dt, distancia, jogador);
        }

        private void Disparar(Transform jogador, bool acertou)
        {
            TirosDisparados++;
            tempoFlashTiro = DuracaoFlashTiro;
            Vector3 boca = cano != null ? cano.position : transform.position + Vector3.up * 1.4f;
            if (temAtirar) animador.SetTrigger(ParamAtirar);
            PoolPiratas.EmitirFumaca(boca);
            SistemaAudio.Tocar("pirata_tiro", boca);
            if (acertou && jogador != null)
            {
                AplicarDanoNoAlvo(jogador, new Dano(config.dano, TipoDano.Perfuracao, Faccao.Piratas, "atirador"));
            }
            else if (jogador != null && Ondas.Instancia != null)
            {
                // Errou: respingo perto do jogador, para ele perceber que foi tiro.
                Vector3 perto = jogador.position + new Vector3(Mathf.Sin(Time.time * 7.3f), 0f, Mathf.Cos(Time.time * 5.1f)) * 1.6f;
                perto.y = Ondas.Instancia.AlturaEm(perto);
                Respingos.Em(perto, 0.35f);
            }
        }

        private static void AplicarDanoNoAlvo(Transform jogador, in Dano dano)
        {
            if (jogador == null) return;
            Partida partida = Partida.Instancia;
            var local = partida != null ? partida.Jogador : null;
            if (local != null && (jogador == local.Transform || jogador.IsChildOf(local.Transform)))
            {
                // Mantém invencibilidade, segunda chance e eventos do jogador deste aparelho.
                partida.DanoNoJogador(dano);
                return;
            }

            IJogadorAlvo alvo = jogador.GetComponentInParent<IJogadorAlvo>();
            if (alvo != null && alvo.Local)
            {
                if (partida != null) partida.DanoNoJogador(dano);
                return;
            }
            IDanificavel receptor = alvo as IDanificavel ?? jogador.GetComponentInParent<IDanificavel>();
            receptor?.ReceberDano(dano);
        }

        private void AtualizarVisual(float dt, float distanciaJogador, Transform jogador)
        {
            bool exposto = logica.Exposto;
            float alvo = exposto ? 0f : alturaAbaixado;
            float velocidade = Mathf.Abs(alturaAbaixado) / Mathf.Max(0.05f, Mathf.Min(config.levantar, config.abaixar));
            alturaAtual = dt > 0f ? Mathf.MoveTowards(alturaAtual, alvo, velocidade * dt) : alvo;
            if (corpo != null) corpo.localPosition = corpoLocalBase + Vector3.up * alturaAtual;
            if (colisorCorpo != null && colisorCorpo.enabled != exposto) colisorCorpo.enabled = exposto;
            if (alvoMira != null && alvoMira.enabled != exposto) alvoMira.enabled = exposto;
            if (temMirando) animador.SetBool(ParamMirando, logica.Fase == FaseAtirador.Mirando);

            if (tempoFlashTiro > 0f) tempoFlashTiro = Mathf.Max(0f, tempoFlashTiro - dt);

            if (brilhoAviso != null)
                AtualizarBrilhoCano(dt, distanciaJogador, jogador);
        }

        private void AtualizarBrilhoCano(float dt, float distanciaJogador, Transform jogador)
        {
            float progresso = logica.ProgressoMira(config);
            bool mirando = logica.Fase == FaseAtirador.Mirando && progresso > 0f;
            bool flashTiro = tempoFlashTiro > 0f;
            bool mostrar = mirando || flashTiro;

            if (brilhoAviso.gameObject.activeSelf != mostrar)
                brilhoAviso.gameObject.SetActive(mostrar);
            if (!mostrar) return;

            // Compensa a distância para que o pico fique bem legível no celular a 40 m sem parecer grande de perto.
            float dist = Mathf.Clamp(distanciaJogador, 10f, 60f);
            float fatorDistancia = Mathf.Lerp(1.0f, 1.85f, Mathf.InverseLerp(12f, 42f, dist));

            if (jogador != null)
            {
                Vector3 paraOlho = (jogador.position + Vector3.up * 1.55f) - brilhoAviso.position;
                if (paraOlho.sqrMagnitude > 0.001f)
                    brilhoAviso.rotation = Quaternion.LookRotation(paraOlho, Vector3.up);
            }

            if (flashTiro)
            {
                float tFlash = tempoFlashTiro / DuracaoFlashTiro;
                float escalaFlash = Mathf.Lerp(0.10f, 0.50f, tFlash) * fatorDistancia;
                brilhoAviso.localScale = Vector3.one * escalaFlash;
                if (faiscaAviso != null)
                {
                    faiscaAviso.localScale = Vector3.one * Mathf.Lerp(0.4f, 1.25f, tFlash);
                    faiscaAviso.localRotation = Quaternion.Euler(0f, 0f, anguloFaisca + 45f);
                }
                AplicarCorBrilho(Color.white, Color.white, 3.8f, CorFaiscaPico, Color.white, 3.4f);
                return;
            }

            // Janela clara e maior 0,6–0,8 s antes do disparo (config.mirar = 1,2 s).
            float tempoRestante = Mathf.Max(0f, config.mirar - logica.TempoNaFase);
            float tPico = Mathf.Clamp01((InicioPicoAntesDoTiro - tempoRestante) / (InicioPicoAntesDoTiro - PlenoPicoAntesDoTiro));
            float picoSuave = tPico * tPico * (3f - 2f * tPico);
            float urgenciaFinal = Mathf.Clamp01((0.60f - tempoRestante) / 0.60f);

            anguloFaisca += dt * Mathf.Lerp(90f, 360f, picoSuave);
            float cintilacao = 1f + Mathf.Sin(anguloFaisca * Mathf.Deg2Rad * 2.4f) * (0.12f * picoSuave);

            float escalaNucleo = (Mathf.Lerp(0.09f, 0.17f, progresso) + picoSuave * (0.18f + 0.05f * urgenciaFinal)) * fatorDistancia * cintilacao;
            brilhoAviso.localScale = Vector3.one * escalaNucleo;

            if (faiscaAviso != null)
            {
                float escalaEstrela = Mathf.Lerp(0.32f, 1.05f, picoSuave) * (1f + 0.14f * Mathf.Sin(anguloFaisca * Mathf.Deg2Rad * 3.2f));
                faiscaAviso.localScale = Vector3.one * escalaEstrela;
                faiscaAviso.localRotation = Quaternion.Euler(0f, 0f, anguloFaisca);
            }

            Color corNucleo = Color.Lerp(CorNucleoInicio, CorNucleoPico, picoSuave);
            Color brilhoNucleo = Color.Lerp(CorBrilhoInicio, Color.white, picoSuave);
            float intensidadeNucleo = Mathf.Lerp(1.6f, 3.6f, picoSuave) + urgenciaFinal * 0.4f;

            Color corFaisca = Color.Lerp(CorFaiscaInicio, CorFaiscaPico, 0.45f * picoSuave + 0.55f * urgenciaFinal);
            float intensidadeFaisca = Mathf.Lerp(1.5f, 3.2f, picoSuave);

            AplicarCorBrilho(corNucleo, brilhoNucleo, intensidadeNucleo, corFaisca, brilhoNucleo, intensidadeFaisca);
        }

        private void AplicarCorBrilho(
            Color baseNucleo, Color brilhoNucleo, float intensidadeNucleo,
            Color baseFaisca, Color brilhoFaisca, float intensidadeFaisca)
        {
            if (blocoBrilho == null) return;
            if (desenhoNucleo != null)
            {
                blocoBrilho.Clear();
                blocoBrilho.SetColor(IdCorBase, baseNucleo);
                blocoBrilho.SetColor(IdCorBrilho, brilhoNucleo);
                blocoBrilho.SetFloat(IdIntensidade, intensidadeNucleo);
                desenhoNucleo.SetPropertyBlock(blocoBrilho);
            }
            if (desenhoFaisca != null)
            {
                blocoBrilho.Clear();
                blocoBrilho.SetColor(IdCorBase, baseFaisca);
                blocoBrilho.SetColor(IdCorBrilho, brilhoFaisca);
                blocoBrilho.SetFloat(IdIntensidade, intensidadeFaisca);
                desenhoFaisca.SetPropertyBlock(blocoBrilho);
            }
        }

        private void AplicarMorto(float t)
        {
            // Tomba para trás e afunda atrás da amurada (sem animação de morte, também lê bem).
            if (corpo == null) return;
            tempoFlashTiro = 0f;
            corpo.localPosition = corpoLocalBase + Vector3.up * Mathf.Lerp(0f, alturaAbaixado * 1.3f, t);
            corpo.localRotation = Quaternion.Euler(Mathf.Lerp(0f, -80f, t), corpo.localEulerAngles.y, 0f);
            if (colisorCorpo != null && colisorCorpo.enabled) colisorCorpo.enabled = false;
            if (alvoMira != null && alvoMira.enabled) alvoMira.enabled = false;
            if (brilhoAviso != null && brilhoAviso.gameObject.activeSelf) brilhoAviso.gameObject.SetActive(false);
        }
    }
}

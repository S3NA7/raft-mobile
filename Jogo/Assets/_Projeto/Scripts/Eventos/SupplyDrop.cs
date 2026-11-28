using System.Collections.Generic;
using Jogo.Audio;
using Jogo.Core;
using Jogo.Efeitos;
using Jogo.Interacao;
using Jogo.Mundo;
using UnityEngine;

namespace Jogo.Eventos
{
    /// <summary>
    /// Caixa de suprimentos da E7 (GDD 12.3 + M2-03): cai de paraquedas balançando (cinemático), boia na água com a
    /// mesma conta de ondas (Ondas.AlturaEm), o paraquedas murcha e some, emite coluna de fumaça fina e alta
    /// (≤ 10 partículas billboard) para não se perder entre as ondas, e o jogador abre com o Usar.
    /// Some sozinha depois de 8 minutos sem ninguém pegar.
    /// </summary>
    public class SupplyDrop : MonoBehaviour, IInteragivel
    {
        private const int MaxParticulasFumaca = 10;

        [SerializeField] private float velocidadeQueda = 4f;
        [SerializeField] private float tempoNaAguaMaximo = 480f;
        [SerializeField] private Transform paraquedas;
        [SerializeField] private Transform paraquedasMurcho;

        private readonly List<PilhaItem> loot = new List<PilhaItem>(6);
        private bool naAgua;
        private float relogioAgua;
        private float relogioMurcho;
        private float fase;
        private float rumo;
        private bool encerrado;
        private PoolObjetos pool;
        private string chavePool;

        private ParticleSystem colunaFumaca;
        private ParticleSystem.Particle[] bufferFumaca;

        public int Tier { get; private set; }
        public bool Ativo => isActiveAndEnabled;
        public float TempoRestante => naAgua ? Mathf.Max(0f, tempoNaAguaMaximo - relogioAgua) : tempoNaAguaMaximo;
        public IReadOnlyList<PilhaItem> Loot => loot;
        public int Prioridade => 30;

        /// <summary>Some do mundo (pego ou expirado).</summary>
        public event System.Action<SupplyDrop> Terminou;

        public void VincularPool(PoolObjetos dono, string chave)
        {
            pool = dono;
            chavePool = chave;
            pool.Registrar(chave, gameObject);
        }

        private void Awake()
        {
            GarantirColunaFumaca();
        }

        public void Configurar(int tier, IReadOnlyList<PilhaItem> itens, bool jaNaAgua, float tempoRestante)
        {
            GarantirColunaFumaca();
            Tier = tier;
            loot.Clear();
            for (int i = 0; i < itens.Count; i++) loot.Add(itens[i]);
            naAgua = jaNaAgua;
            relogioAgua = jaNaAgua ? Mathf.Max(0f, tempoNaAguaMaximo - tempoRestante) : 0f;
            relogioMurcho = 0f;
            if (paraquedas != null) paraquedas.gameObject.SetActive(!jaNaAgua);
            if (paraquedasMurcho != null) paraquedasMurcho.gameObject.SetActive(false);
            fase = Random.value * 10f;
            rumo = transform.eulerAngles.y;
            encerrado = false;

            if (colunaFumaca != null)
            {
                colunaFumaca.Clear(true);
                colunaFumaca.Play(false);
            }
        }

        private void OnEnable()
        {
            RegistroInteracao.RegistrarCone(this, transform);
            OrigemFlutuante.Recentrou += AoRecentrar;
        }

        private void OnDisable()
        {
            RegistroInteracao.RemoverCone(this);
            OrigemFlutuante.Recentrou -= AoRecentrar;
            if (colunaFumaca != null)
                colunaFumaca.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            // Também avisa o diretor se outro sistema desligar/destruir a caixa.
            NotificarFim();
        }

        // A posição da caixa vem do Transform, deslocado pela origem (não somar no transform aqui).
        // Apenas as partículas em World precisam acompanhar o deslocamento da origem flutuante.
        private void AoRecentrar(Vector3 deslocamento)
        {
            RecursosEfeitos.DeslocarParticulas(colunaFumaca, deslocamento, ref bufferFumaca);
        }

        private void GarantirColunaFumaca()
        {
            if (colunaFumaca != null) return;
            bufferFumaca = new ParticleSystem.Particle[MaxParticulasFumaca];

            var obj = new GameObject("ColunaFumacaDrop");
            obj.transform.SetParent(transform, false);
            obj.transform.localPosition = new Vector3(0f, 0.55f, 0f);

            colunaFumaca = obj.AddComponent<ParticleSystem>();
            colunaFumaca.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = colunaFumaca.main;
            main.loop = true;
            main.playOnAwake = false;
            main.duration = 5f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(4.4f, 5.0f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(2.65f, 3.05f); // sobe ~13–14 m acima das ondas
            main.startSize = new ParticleSystem.MinMaxCurve(0.55f, 0.72f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(1.00f, 0.42f, 0.14f, 0.80f),
                new Color(1.00f, 0.56f, 0.22f, 0.72f));
            main.gravityModifier = -0.02f;
            main.maxParticles = MaxParticulasFumaca; // <= 10 (barato em overdraw)
            main.simulationSpace = ParticleSystemSimulationSpace.World;

            var emissao = colunaFumaca.emission;
            emissao.enabled = true;
            emissao.rateOverTime = 2.0f;

            var forma = colunaFumaca.shape;
            forma.enabled = true;
            forma.shapeType = ParticleSystemShapeType.Cone;
            forma.angle = 3.5f; // coluna fina e vertical
            forma.radius = 0.14f;
            forma.rotation = new Vector3(-90f, 0f, 0f);

            var corVida = colunaFumaca.colorOverLifetime;
            corVida.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[]
                {
                    new GradientColorKey(new Color(1.00f, 0.38f, 0.12f), 0.00f),
                    new GradientColorKey(new Color(1.00f, 0.64f, 0.34f), 0.45f),
                    new GradientColorKey(new Color(0.96f, 0.88f, 0.80f), 1.00f),
                },
                new[]
                {
                    new GradientAlphaKey(0.00f, 0.00f),
                    new GradientAlphaKey(0.82f, 0.12f),
                    new GradientAlphaKey(0.62f, 0.68f),
                    new GradientAlphaKey(0.00f, 1.00f),
                });
            corVida.color = grad;

            var tamanho = colunaFumaca.sizeOverLifetime;
            tamanho.enabled = true;
            tamanho.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.58f, 1f, 1.95f));

            var psr = obj.GetComponent<ParticleSystemRenderer>();
            psr.renderMode = ParticleSystemRenderMode.Billboard;
            RecursosEfeitos.ConfigurarRendererBarato(psr, RecursosEfeitos.ObterMaterialParticulaAlpha());
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            Ondas ondas = Ondas.Instancia;
            float agua = ondas != null ? ondas.AlturaEm(transform.position) : 0f;
            if (!naAgua)
            {
                fase += dt;
                Vector3 p = transform.position;
                p.y -= velocidadeQueda * dt;
                transform.position = p;
                transform.rotation = Quaternion.Euler(Mathf.Sin(fase * 1.3f) * 8f, rumo, Mathf.Cos(fase * 1.1f) * 8f);
                if (p.y <= agua)
                {
                    naAgua = true;
                    Respingos.Em(new Vector3(p.x, agua, p.z), 1.5f);
                    SistemaAudio.Tocar("drop_agua", p);
                    if (paraquedas != null) paraquedas.gameObject.SetActive(false);
                    if (paraquedasMurcho != null) paraquedasMurcho.gameObject.SetActive(true);
                    relogioMurcho = 3f;
                }
                return;
            }

            // Boiando: acompanha a onda (pivô na linha d'água) e volta a ficar nivelada.
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.Euler(0f, rumo, 0f), 1f - Mathf.Exp(-3f * dt));
            Vector3 posicao = transform.position;
            posicao.y = Mathf.Lerp(posicao.y, agua, 1f - Mathf.Exp(-6f * dt));
            transform.position = posicao;
            if (relogioMurcho > 0f)
            {
                relogioMurcho -= dt;
                if (relogioMurcho <= 0f && paraquedasMurcho != null) paraquedasMurcho.gameObject.SetActive(false);
            }
            relogioAgua += dt;
            if (relogioAgua >= tempoNaAguaMaximo) Encerrar();
        }

        public bool PodeInteragir(in ContextoInteracao contexto) => !encerrado && naAgua && loot.Count > 0;

        public string Rotulo(in ContextoInteracao contexto) => Textos.T("evento.abrir_caixa");

        public ResultadoInteracao Interagir(in ContextoInteracao contexto)
        {
            if (encerrado || !naAgua || loot.Count == 0) return ResultadoInteracao.Indisponivel;
            for (int i = 0; i < loot.Count; i++) contexto.capacidades.Dar(loot[i].id, loot[i].quantidade);
            loot.Clear();
            SistemaAudio.Tocar("bau_abre", transform.position);
            Encerrar();
            return ResultadoInteracao.Concluida;
        }

        private void Encerrar()
        {
            if (encerrado) return;
            try { NotificarFim(); }
            finally
            {
                if (pool != null) pool.Devolver(chavePool, gameObject);
                else Destroy(gameObject);
            }
        }

        private void NotificarFim()
        {
            if (encerrado) return;
            encerrado = true;
            loot.Clear();
            var avisar = Terminou;
            Terminou = null; // não retém o diretor da utilização anterior no pool
            avisar?.Invoke(this);
        }
    }
}

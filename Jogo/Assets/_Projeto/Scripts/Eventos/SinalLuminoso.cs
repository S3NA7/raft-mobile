using Jogo.Audio;
using Jogo.Core;
using Jogo.Efeitos;
using Jogo.Mundo;
using UnityEngine;

namespace Jogo.Eventos
{
    /// <summary>
    /// O sinal brilhante voando (E7 + M2-03): sobe rápido, freia e estoura em ~3,2 s com rastro e fumaça
    /// de alto contraste (visível contra céu claro diurno e brilhante à noite com halo aditivo).
    /// Reaproveitado via <see cref="PoolObjetos"/>, ≤ 12 partículas simultâneas e zero alocação por quadro.
    /// </summary>
    public class SinalLuminoso : MonoBehaviour
    {
        private const int MaxParticulasFumaca = 12;
        private const float DuracaoEstouro = 0.38f;

        private static readonly Color CorHaloVoo = new Color(1.00f, 0.56f, 0.16f, 0.90f);
        private static readonly Color CorHaloEstouro = new Color(1.00f, 0.88f, 0.52f, 1.00f);

        [SerializeField] private float velocidadeInicial = 38f;
        [SerializeField] private float duracao = 3.2f;

        private Vector3 velocidade;
        private float vida;
        private float tempoEstouro;
        private bool estourando;
        private float fasePulso;

        private PoolObjetos pool;
        private string chavePool;

        private Transform corpoEsfera;
        private TrailRenderer rastro;
        private ParticleSystem fumaca;
        private ParticleSystem.Particle[] bufferFumaca;
        private Transform halo;
        private MeshRenderer rendHalo;
        private MaterialPropertyBlock bloco;
        private bool visuaisProntos;

        public void VincularPool(PoolObjetos dono, string chave)
        {
            pool = dono;
            chavePool = chave;
        }

        private void Awake()
        {
            PrepararVisuais();
        }

        private void OnEnable() => OrigemFlutuante.Recentrou += AoRecentrar;

        private void OnDisable()
        {
            OrigemFlutuante.Recentrou -= AoRecentrar;
            if (rastro != null) rastro.emitting = false;
            if (fumaca != null) fumaca.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }

        private void AoRecentrar(Vector3 deslocamento)
        {
            // A raiz e o TrailRenderer já são movidos pela OrigemFlutuante; só partículas em World precisam somar.
            RecursosEfeitos.DeslocarParticulas(fumaca, deslocamento, ref bufferFumaca);
        }

        public void Lancar(Vector3 direcao)
        {
            PrepararVisuais();
            velocidade = direcao.sqrMagnitude > 1e-6f ? direcao.normalized * velocidadeInicial : Vector3.up * velocidadeInicial;
            vida = duracao;
            estourando = false;
            tempoEstouro = 0f;
            fasePulso = 0f;

            if (corpoEsfera != null) corpoEsfera.gameObject.SetActive(true);
            if (halo != null) halo.gameObject.SetActive(true);

            if (rastro != null)
            {
                rastro.Clear();
                rastro.emitting = true;
            }
            if (fumaca != null)
            {
                fumaca.Clear(true);
                fumaca.Play(false);
            }
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (estourando)
            {
                AtualizarEstouro(dt);
                return;
            }

            velocidade += Physics.gravity * 0.25f * dt;
            transform.position += velocidade * dt;
            fasePulso += dt * 18f;
            AtualizarHaloVoo();

            vida -= dt;
            if (vida <= 0f)
            {
                SistemaAudio.Tocar("sinalizador_estouro", transform.position);
                IniciarEstouro();
            }
        }

        private void IniciarEstouro()
        {
            estourando = true;
            tempoEstouro = DuracaoEstouro;
            if (corpoEsfera != null) corpoEsfera.gameObject.SetActive(false);
            if (rastro != null) rastro.emitting = false;
            if (fumaca != null) fumaca.Stop(false, ParticleSystemStopBehavior.StopEmitting);
        }

        private void AtualizarEstouro(float dt)
        {
            tempoEstouro -= dt;
            float u = 1f - Mathf.Clamp01(tempoEstouro / DuracaoEstouro);

            if (halo != null && rendHalo != null)
            {
                Camera cam = RecursosEfeitos.ObterCameraPrincipal();
                if (cam != null) halo.rotation = cam.transform.rotation;

                float escala = Mathf.Lerp(2.4f, 6.2f, u);
                halo.localScale = new Vector3(escala, escala, 1f);

                float alfa = (1f - u) * (1f - u);
                Color cor = Color.Lerp(CorHaloEstouro, CorHaloVoo, u);
                cor.a = alfa;
                bloco.Clear();
                bloco.SetColor(RecursosEfeitos.IdBaseColor, cor);
                bloco.SetColor(RecursosEfeitos.IdColor, cor);
                rendHalo.SetPropertyBlock(bloco);
            }

            if (tempoEstouro <= 0f)
            {
                estourando = false;
                if (pool != null && !string.IsNullOrEmpty(chavePool))
                    pool.Devolver(chavePool, gameObject);
                else
                    Destroy(gameObject);
            }
        }

        private void AtualizarHaloVoo()
        {
            if (halo == null || rendHalo == null) return;
            Camera cam = RecursosEfeitos.ObterCameraPrincipal();
            if (cam != null) halo.rotation = cam.transform.rotation;

            float pulso = 0.88f + 0.24f * Mathf.Sin(fasePulso);
            float escala = 2.0f * pulso;
            halo.localScale = new Vector3(escala, escala, 1f);

            bloco.Clear();
            bloco.SetColor(RecursosEfeitos.IdBaseColor, CorHaloVoo);
            bloco.SetColor(RecursosEfeitos.IdColor, CorHaloVoo);
            rendHalo.SetPropertyBlock(bloco);
        }

        private void PrepararVisuais()
        {
            if (visuaisProntos) return;
            visuaisProntos = true;

            bloco = new MaterialPropertyBlock();
            bufferFumaca = new ParticleSystem.Particle[MaxParticulasFumaca];

            if (transform.childCount > 0)
                corpoEsfera = transform.GetChild(0);

            // 1. Rastro de alto contraste: ponta incandescente (noite) -> carmim/fumacento escuro (céu claro).
            rastro = GetComponent<TrailRenderer>();
            if (rastro != null)
            {
                rastro.time = 1.85f;
                rastro.minVertexDistance = 0.25f;
                rastro.startWidth = 0.46f;
                rastro.endWidth = 0.08f;
                RecursosEfeitos.ConfigurarRendererBarato(rastro, RecursosEfeitos.ObterMaterialParticulaAlpha());

                var gradRastro = new Gradient();
                gradRastro.SetKeys(
                    new[]
                    {
                        new GradientColorKey(new Color(1.00f, 0.88f, 0.42f), 0.00f),
                        new GradientColorKey(new Color(0.92f, 0.22f, 0.08f), 0.20f),
                        new GradientColorKey(new Color(0.36f, 0.14f, 0.14f), 0.62f),
                        new GradientColorKey(new Color(0.22f, 0.20f, 0.22f), 1.00f),
                    },
                    new[]
                    {
                        new GradientAlphaKey(0.98f, 0.00f),
                        new GradientAlphaKey(0.86f, 0.38f),
                        new GradientAlphaKey(0.55f, 0.78f),
                        new GradientAlphaKey(0.00f, 1.00f),
                    });
                rastro.colorGradient = gradRastro;
            }

            // 2. Fumaça espessa de alto contraste (<= 12 partículas, material compartilhado).
            var objFumaca = new GameObject("FumacaSinal");
            objFumaca.transform.SetParent(transform, false);
            fumaca = objFumaca.AddComponent<ParticleSystem>();
            fumaca.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = fumaca.main;
            main.loop = true;
            main.playOnAwake = false;
            main.duration = 2f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.15f, 1.55f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.2f, 0.65f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.55f, 0.90f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(0.68f, 0.18f, 0.12f, 0.76f),
                new Color(0.28f, 0.20f, 0.22f, 0.72f));
            main.gravityModifier = -0.04f;
            main.maxParticles = MaxParticulasFumaca; // <= 12
            main.simulationSpace = ParticleSystemSimulationSpace.World;

            var emissao = fumaca.emission;
            emissao.enabled = true;
            emissao.rateOverTime = 7.5f;

            var forma = fumaca.shape;
            forma.enabled = true;
            forma.shapeType = ParticleSystemShapeType.Sphere;
            forma.radius = 0.16f;

            var corVida = fumaca.colorOverLifetime;
            corVida.enabled = true;
            var gradFumaca = new Gradient();
            gradFumaca.SetKeys(
                new[]
                {
                    new GradientColorKey(new Color(0.95f, 0.34f, 0.14f), 0.00f),
                    new GradientColorKey(new Color(0.36f, 0.18f, 0.18f), 0.35f),
                    new GradientColorKey(new Color(0.26f, 0.25f, 0.27f), 1.00f),
                },
                new[]
                {
                    new GradientAlphaKey(0.00f, 0.00f),
                    new GradientAlphaKey(0.78f, 0.15f),
                    new GradientAlphaKey(0.52f, 0.65f),
                    new GradientAlphaKey(0.00f, 1.00f),
                });
            corVida.color = gradFumaca;

            var tamanho = fumaca.sizeOverLifetime;
            tamanho.enabled = true;
            tamanho.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.65f, 1f, 2.2f));

            var psr = objFumaca.GetComponent<ParticleSystemRenderer>();
            psr.renderMode = ParticleSystemRenderMode.Billboard;
            RecursosEfeitos.ConfigurarRendererBarato(psr, RecursosEfeitos.ObterMaterialParticulaAlpha());

            // 3. Halo aditivo billboard para leitura forte à noite sem depender de bloom nem Light.
            var objHalo = new GameObject("HaloSinal");
            objHalo.transform.SetParent(transform, false);
            objHalo.AddComponent<MeshFilter>().sharedMesh = RecursosEfeitos.MalhaQuadBillboard();
            rendHalo = objHalo.AddComponent<MeshRenderer>();
            RecursosEfeitos.ConfigurarRendererBarato(rendHalo, RecursosEfeitos.ObterMaterialParticulaAditiva());
            halo = objHalo.transform;
        }
    }
}

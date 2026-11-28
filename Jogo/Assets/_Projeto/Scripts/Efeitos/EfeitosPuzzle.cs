using Jogo.Core;
using Jogo.Mundo;
using UnityEngine;

namespace Jogo.Efeitos
{
    /// <summary>
    /// Retorno visual leve para puzzles (M2-03):
    /// - feixe/orbe energético curto do pool viajando do gatilho acionado até a porta ou recompensa;
    /// - pulso de erro distinto (anel expansivo rubi + faíscas vermelhas) ao errar uma sequência.
    ///
    /// Usa um único <see cref="ParticleSystem"/> compartilhado (maxParticles = 12), <see cref="PoolObjetos"/>,
    /// materiais compartilhados de <see cref="RecursosEfeitos"/>, sem Light dinâmico e com zero alocação por quadro.
    /// </summary>
    public sealed class EfeitosPuzzle : MonoBehaviour
    {
        private const string ChaveFeixe = "feixe_puzzle";
        private const string ChaveErro = "erro_puzzle";
        private const int MaxParticulas = 12;

        private static readonly Color CorPasso = new Color(0.32f, 0.94f, 1.00f, 1f);
        private static readonly Color CorResolvido = new Color(1.00f, 0.85f, 0.30f, 1f);
        private static readonly Color CorErro = new Color(1.00f, 0.16f, 0.18f, 1f);

        private static EfeitosPuzzle instancia;

        private PoolObjetos pool;
        private ParticleSystem particulas;
        private ParticleSystem.Particle[] bufferParticulas;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void LimparEstaticos() => instancia = null;

        private static EfeitosPuzzle Garantir()
        {
            if (instancia != null) return instancia;
            var obj = new GameObject("Efeitos de puzzles");
            instancia = obj.AddComponent<EfeitosPuzzle>();
            return instancia;
        }

        private void Awake()
        {
            if (instancia != null && instancia != this)
            {
                Destroy(gameObject);
                return;
            }
            instancia = this;
            pool = new PoolObjetos("Pool efeitos puzzle", 12, 6);
            bufferParticulas = new ParticleSystem.Particle[MaxParticulas];
            CriarSistemaParticulas();
        }

        private void OnEnable() => OrigemFlutuante.Recentrou += AoRecentrar;
        private void OnDisable() => OrigemFlutuante.Recentrou -= AoRecentrar;

        private void OnDestroy()
        {
            if (instancia == this) instancia = null;
        }

        private void AoRecentrar(Vector3 deslocamento)
        {
            RecursosEfeitos.DeslocarParticulas(particulas, deslocamento, ref bufferParticulas);
        }

        private void CriarSistemaParticulas()
        {
            var filho = new GameObject("ParticulasPuzzle");
            filho.transform.SetParent(transform, false);
            particulas = filho.AddComponent<ParticleSystem>();
            particulas.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = particulas.main;
            main.loop = false;
            main.playOnAwake = false;
            main.duration = 1f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.35f, 0.62f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.4f, 3.2f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.18f, 0.34f);
            main.gravityModifier = 0.25f;
            main.maxParticles = MaxParticulas; // <= 12
            main.simulationSpace = ParticleSystemSimulationSpace.World;

            var emissao = particulas.emission;
            emissao.enabled = false; // só sob demanda via Emit()

            var forma = particulas.shape;
            forma.enabled = true;
            forma.shapeType = ParticleSystemShapeType.Sphere;
            forma.radius = 0.20f;

            var corVida = particulas.colorOverLifetime;
            corVida.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[]
                {
                    new GradientAlphaKey(0.95f, 0f),
                    new GradientAlphaKey(0.80f, 0.45f),
                    new GradientAlphaKey(0f, 1f),
                });
            corVida.color = grad;

            var tamanho = particulas.sizeOverLifetime;
            tamanho.enabled = true;
            tamanho.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0.15f));

            var psr = filho.GetComponent<ParticleSystemRenderer>();
            psr.renderMode = ParticleSystemRenderMode.Billboard;
            RecursosEfeitos.ConfigurarRendererBarato(psr, RecursosEfeitos.ObterMaterialParticulaAditiva());
        }

        /// <summary>Dispara um feixe luminoso curto do gatilho acionado até a porta/recompensa.</summary>
        public static void EmitirFeixeGatilho(Vector3 origem, Vector3 destino, bool resolvido)
        {
            EfeitosPuzzle sistema = Garantir();
            if (sistema == null) return;
            sistema.DispararFeixe(origem, destino, resolvido);
        }

        /// <summary>Dispara um pulso rubi distinto + faíscas vermelhas no gatilho que errou a sequência.</summary>
        public static void EmitirErroSequencia(Vector3 ponto, bool principal = true)
        {
            EfeitosPuzzle sistema = Garantir();
            if (sistema == null) return;
            sistema.DispararErro(ponto, principal);
        }

        internal void EmitirEstouro(Vector3 posicao, Color cor, int quantidade, float velocidade)
        {
            if (particulas == null || quantidade <= 0) return;
            var main = particulas.main;
            main.startSpeed = new ParticleSystem.MinMaxCurve(velocidade * 0.55f, velocidade);
            var ep = new ParticleSystem.EmitParams
            {
                position = posicao,
                startColor = cor,
                applyShapeToPosition = true,
            };
            particulas.Emit(ep, Mathf.Clamp(quantidade, 1, MaxParticulas));
        }

        private void DispararFeixe(Vector3 origem, Vector3 destino, bool resolvido)
        {
            GameObject obj = pool.TentarPegar(ChaveFeixe);
            FeixePuzzle feixe;
            if (obj == null)
            {
                obj = CriarObjetoFeixe();
                pool.Registrar(ChaveFeixe, obj);
                feixe = obj.GetComponent<FeixePuzzle>();
            }
            else
            {
                feixe = obj.GetComponent<FeixePuzzle>();
            }

            if (feixe == null) return;

            Color cor = resolvido ? CorResolvido : CorPasso;
            EmitirEstouro(origem, cor, resolvido ? 5 : 3, 1.9f);
            feixe.Iniciar(this, pool, ChaveFeixe, origem, destino, cor, resolvido);
        }

        private void DispararErro(Vector3 ponto, bool principal)
        {
            GameObject obj = pool.TentarPegar(ChaveErro);
            PulsoErroPuzzle pulso;
            if (obj == null)
            {
                obj = CriarObjetoErro();
                pool.Registrar(ChaveErro, obj);
                pulso = obj.GetComponent<PulsoErroPuzzle>();
            }
            else
            {
                pulso = obj.GetComponent<PulsoErroPuzzle>();
            }

            if (pulso != null)
                pulso.Iniciar(pool, ChaveErro, ponto, principal);

            EmitirEstouro(ponto + Vector3.up * 0.45f, CorErro, principal ? 6 : 3, principal ? 2.8f : 1.7f);
        }

        private static GameObject CriarObjetoFeixe()
        {
            var raiz = new GameObject("FeixePuzzle");

            // Núcleo luminoso (octaedro simples, 8 triângulos)
            var nucleo = new GameObject("Nucleo");
            nucleo.transform.SetParent(raiz.transform, false);
            nucleo.transform.localScale = Vector3.one * 0.24f;
            nucleo.AddComponent<MeshFilter>().sharedMesh = RecursosEfeitos.MalhaOctaedro();
            var rendNucleo = nucleo.AddComponent<MeshRenderer>();
            RecursosEfeitos.ConfigurarRendererBarato(rendNucleo, RecursosEfeitos.ObterMaterialEmissivo());

            // Halo billboard aditivo (2 triângulos)
            var halo = new GameObject("Halo");
            halo.transform.SetParent(raiz.transform, false);
            halo.transform.localScale = Vector3.one * 0.72f;
            halo.AddComponent<MeshFilter>().sharedMesh = RecursosEfeitos.MalhaQuadBillboard();
            var rendHalo = halo.AddComponent<MeshRenderer>();
            RecursosEfeitos.ConfigurarRendererBarato(rendHalo, RecursosEfeitos.ObterMaterialParticulaAditiva());

            // Rastro curto aditivo
            var rastro = raiz.AddComponent<TrailRenderer>();
            rastro.time = 0.26f;
            rastro.minVertexDistance = 0.14f;
            rastro.startWidth = 0.22f;
            rastro.endWidth = 0.02f;
            rastro.numCornerVertices = 0;
            rastro.numCapVertices = 0;
            RecursosEfeitos.ConfigurarRendererBarato(rastro, RecursosEfeitos.ObterMaterialParticulaAditiva());

            var comp = raiz.AddComponent<FeixePuzzle>();
            comp.Vincular(nucleo.transform, rendNucleo, halo.transform, rendHalo, rastro);
            return raiz;
        }

        private static GameObject CriarObjetoErro()
        {
            var raiz = new GameObject("PulsoErroPuzzle");

            // Anel expansivo no plano horizontal (32 triângulos)
            var anel = new GameObject("Anel");
            anel.transform.SetParent(raiz.transform, false);
            anel.AddComponent<MeshFilter>().sharedMesh = RecursosEfeitos.MalhaAnel();
            var rendAnel = anel.AddComponent<MeshRenderer>();
            RecursosEfeitos.ConfigurarRendererBarato(rendAnel, RecursosEfeitos.ObterMaterialParticulaAditiva());

            // Clarão rubi central billboard (2 triângulos)
            var clarao = new GameObject("Clarao");
            clarao.transform.SetParent(raiz.transform, false);
            clarao.AddComponent<MeshFilter>().sharedMesh = RecursosEfeitos.MalhaQuadBillboard();
            var rendClarao = clarao.AddComponent<MeshRenderer>();
            RecursosEfeitos.ConfigurarRendererBarato(rendClarao, RecursosEfeitos.ObterMaterialParticulaAditiva());

            var comp = raiz.AddComponent<PulsoErroPuzzle>();
            comp.Vincular(anel.transform, rendAnel, clarao.transform, rendClarao);
            return raiz;
        }

        // ---------- Componentes de pool ----------

        private sealed class FeixePuzzle : MonoBehaviour
        {
            private Transform nucleo;
            private MeshRenderer rendNucleo;
            private Transform halo;
            private MeshRenderer rendHalo;
            private TrailRenderer rastro;
            private MaterialPropertyBlock bloco;
            private Gradient gradienteRastro;
            private GradientColorKey[] chavesCor;
            private GradientAlphaKey[] chavesAlfa;

            private EfeitosPuzzle dono;
            private PoolObjetos pool;
            private string chavePool;
            private Vector3 origem;
            private Vector3 destino;
            private float alturaArco;
            private float duracao;
            private float tempo;
            private float tempoSaida;
            private bool chegou;
            private bool resolvido;
            private Color cor;

            public void Vincular(Transform n, MeshRenderer rn, Transform h, MeshRenderer rh, TrailRenderer t)
            {
                nucleo = n;
                rendNucleo = rn;
                halo = h;
                rendHalo = rh;
                rastro = t;
                bloco = new MaterialPropertyBlock();
                gradienteRastro = new Gradient();
                chavesCor = new GradientColorKey[2];
                chavesAlfa = new[]
                {
                    new GradientAlphaKey(0.95f, 0f),
                    new GradientAlphaKey(0.45f, 0.55f),
                    new GradientAlphaKey(0f, 1f),
                };
            }

            public void Iniciar(EfeitosPuzzle pai, PoolObjetos p, string chave, Vector3 de, Vector3 para, Color corFeixe, bool ehResolvido)
            {
                dono = pai;
                pool = p;
                chavePool = chave;
                origem = de;
                destino = para;
                cor = corFeixe;
                resolvido = ehResolvido;
                float dist = Vector3.Distance(de, para);
                duracao = Mathf.Clamp(0.28f + dist * 0.022f, 0.32f, 0.65f);
                alturaArco = Mathf.Clamp(dist * 0.22f, 0.65f, 3.8f);
                tempo = 0f;
                tempoSaida = 0f;
                chegou = false;

                transform.position = origem;

                if (nucleo != null) nucleo.gameObject.SetActive(true);
                if (halo != null) halo.gameObject.SetActive(true);

                AplicarCores(1f);

                if (rastro != null)
                {
                    chavesCor[0] = new GradientColorKey(Color.Lerp(cor, Color.white, 0.35f), 0f);
                    chavesCor[1] = new GradientColorKey(cor, 1f);
                    gradienteRastro.SetKeys(chavesCor, chavesAlfa);
                    rastro.colorGradient = gradienteRastro;
                    rastro.startWidth = ehResolvido ? 0.30f : 0.20f;
                    rastro.Clear();
                    rastro.emitting = true;
                }
            }

            private void OnEnable() => OrigemFlutuante.Recentrou += AoRecentrar;
            private void OnDisable()
            {
                OrigemFlutuante.Recentrou -= AoRecentrar;
                if (rastro != null) rastro.emitting = false;
            }

            private void AoRecentrar(Vector3 deslocamento)
            {
                origem += deslocamento;
                destino += deslocamento;
            }

            private void Update()
            {
                float dt = Time.deltaTime;
                if (!chegou)
                {
                    tempo += dt;
                    float u = Mathf.Clamp01(tempo / duracao);
                    float suave = u * u * (3f - 2f * u);
                    Vector3 pos = Vector3.LerpUnclamped(origem, destino, suave);
                    pos.y += Mathf.Sin(u * Mathf.PI) * alturaArco;
                    transform.position = pos;

                    if (nucleo != null)
                        nucleo.Rotate(240f * dt, 360f * dt, 0f, Space.Self);

                    Camera cam = RecursosEfeitos.ObterCameraPrincipal();
                    if (halo != null && cam != null)
                    {
                        halo.rotation = cam.transform.rotation;
                        float s = (resolvido ? 0.95f : 0.68f) * (0.85f + 0.25f * Mathf.Sin(tempo * 26f));
                        halo.localScale = new Vector3(s, s, 1f);
                    }

                    if (u >= 1f)
                    {
                        chegou = true;
                        tempoSaida = 0.28f;
                        if (rastro != null) rastro.emitting = false;
                        if (nucleo != null) nucleo.gameObject.SetActive(false);
                        if (halo != null) halo.gameObject.SetActive(false);
                        if (dono != null)
                            dono.EmitirEstouro(destino, cor, resolvido ? 9 : 5, resolvido ? 3.4f : 2.3f);
                    }
                    return;
                }

                tempoSaida -= dt;
                if (tempoSaida <= 0f)
                {
                    if (pool != null) pool.Devolver(chavePool, gameObject);
                    else gameObject.SetActive(false);
                }
            }

            private void AplicarCores(float alfa)
            {
                if (bloco == null) return;
                if (rendNucleo != null)
                {
                    bloco.Clear();
                    bloco.SetColor(RecursosEfeitos.IdCorBase, cor);
                    bloco.SetColor(RecursosEfeitos.IdCorBrilho, Color.white);
                    bloco.SetFloat(RecursosEfeitos.IdIntensidade, resolvido ? 2.8f : 2.2f);
                    rendNucleo.SetPropertyBlock(bloco);
                }
                if (rendHalo != null)
                {
                    Color cHalo = new Color(cor.r, cor.g, cor.b, alfa * 0.85f);
                    bloco.Clear();
                    bloco.SetColor(RecursosEfeitos.IdBaseColor, cHalo);
                    bloco.SetColor(RecursosEfeitos.IdColor, cHalo);
                    rendHalo.SetPropertyBlock(bloco);
                }
            }
        }

        private sealed class PulsoErroPuzzle : MonoBehaviour
        {
            private Transform anel;
            private MeshRenderer rendAnel;
            private Transform clarao;
            private MeshRenderer rendClarao;
            private MaterialPropertyBlock bloco;

            private PoolObjetos pool;
            private string chavePool;
            private Vector3 centroBase;
            private float tempo;
            private float duracao;
            private float raioMaximo;

            public void Vincular(Transform a, MeshRenderer ra, Transform c, MeshRenderer rc)
            {
                anel = a;
                rendAnel = ra;
                clarao = c;
                rendClarao = rc;
                bloco = new MaterialPropertyBlock();
            }

            public void Iniciar(PoolObjetos p, string chave, Vector3 ponto, bool principal)
            {
                pool = p;
                chavePool = chave;
                centroBase = ponto + Vector3.up * 0.35f;
                duracao = principal ? 0.58f : 0.40f;
                raioMaximo = principal ? 2.15f : 1.35f;
                tempo = 0f;
                transform.position = centroBase;
                AtualizarVisual(0f);
            }

            private void OnEnable() => OrigemFlutuante.Recentrou += AoRecentrar;
            private void OnDisable() => OrigemFlutuante.Recentrou -= AoRecentrar;
            private void AoRecentrar(Vector3 deslocamento) => centroBase += deslocamento;

            private void Update()
            {
                tempo += Time.deltaTime;
                float u = Mathf.Clamp01(tempo / duracao);
                AtualizarVisual(u);

                if (u >= 1f)
                {
                    if (pool != null) pool.Devolver(chavePool, gameObject);
                    else gameObject.SetActive(false);
                }
            }

            private void AtualizarVisual(float u)
            {
                float inv = 1f - u;
                float curva = 1f - inv * inv;

                // Tremida lateral curta no começo para leitura distinta de "erro/rejeição" (mesmo em daltonismo).
                float vibracao = Mathf.Sin(u * Mathf.PI * 6f) * 0.09f * inv;
                transform.position = new Vector3(centroBase.x + vibracao, centroBase.y, centroBase.z);

                if (anel != null)
                {
                    float raio = Mathf.Lerp(0.35f, raioMaximo, curva);
                    anel.localScale = new Vector3(raio, 1f, raio);
                    anel.localRotation = Quaternion.Euler(0f, u * 45f, 0f);
                }

                Camera cam = RecursosEfeitos.ObterCameraPrincipal();
                if (clarao != null)
                {
                    if (cam != null) clarao.rotation = cam.transform.rotation;
                    float tam = Mathf.Lerp(0.6f, raioMaximo * 1.15f, curva);
                    clarao.localScale = new Vector3(tam, tam, 1f);
                }

                if (bloco == null) return;
                // Pulsa duas vezes em rubi vivo antes de apagar.
                float piscada = 0.65f + 0.35f * Mathf.Abs(Mathf.Sin(u * Mathf.PI * 2.5f));
                float alfa = inv * inv * piscada;

                Color corAnel = new Color(1.00f, 0.14f, 0.18f, alfa * 0.95f);
                if (rendAnel != null)
                {
                    bloco.Clear();
                    bloco.SetColor(RecursosEfeitos.IdBaseColor, corAnel);
                    bloco.SetColor(RecursosEfeitos.IdColor, corAnel);
                    rendAnel.SetPropertyBlock(bloco);
                }

                Color corClarao = new Color(1.00f, 0.24f, 0.16f, alfa * 0.72f);
                if (rendClarao != null)
                {
                    bloco.Clear();
                    bloco.SetColor(RecursosEfeitos.IdBaseColor, corClarao);
                    bloco.SetColor(RecursosEfeitos.IdColor, corClarao);
                    rendClarao.SetPropertyBlock(bloco);
                }
            }
        }
    }
}

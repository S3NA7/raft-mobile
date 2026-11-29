using System.IO;
using Jogo.Mundo;
using Jogo.Qualidade;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Jogo.Ferramentas
{
    /// <summary>
    /// Monta no editor todos os recursos visuais do P7 (uma única vez, 100% determinístico):
    /// - sprite de vinheta de dano em <c>Assets/_Projeto/UI/Sprites/vinheta_dano.png</c> (P7-02);
    /// - texturas cartoon e materiais leves <c>URP/Particles/Unlit</c> sem sombra (P7-03);
    /// - prefabs de partículas em <c>Assets/_Projeto/Prefabs/Efeitos/</c> (fogo, fumaça, vapor e folhas);
    /// - catálogo em <c>Assets/_Projeto/Resources/CatalogoEfeitos.asset</c>.
    ///
    /// Rodar ANTES de <c>Jogo &gt; Montar estações (modelos)</c> para que a grelha e o purificador
    /// incorporem os prefabs de fogo, fumaça e vapor.
    /// </summary>
    public static class MontarEfeitos
    {
        private const string Raiz = "Assets/_Projeto";
        private const string PastaSpritesUI = Raiz + "/UI/Sprites";
        private const string PastaTexturasParticulas = Raiz + "/Texturas/Particulas";
        private const string PastaMateriaisParticulas = Raiz + "/Materiais/Particulas";
        private const string PastaPrefabsEfeitos = Raiz + "/Prefabs/Efeitos";
        private const string PastaResources = Raiz + "/Resources";

        public const string CaminhoVinhetaDano = PastaSpritesUI + "/vinheta_dano.png";
        public const string CaminhoFogoGrelha = PastaPrefabsEfeitos + "/FogoGrelha.prefab";
        public const string CaminhoFumacaGrelha = PastaPrefabsEfeitos + "/FumacaGrelha.prefab";
        public const string CaminhoVaporPurificador = PastaPrefabsEfeitos + "/VaporPurificador.prefab";
        public const string CaminhoFolhasColeta = PastaPrefabsEfeitos + "/FolhasColeta.prefab";
        public const string CaminhoCatalogo = PastaResources + "/CatalogoEfeitos.asset";

        // A2: recursos de partículas (chama e faíscas) das tochas, velas e lanternas.
        public const string PastaMateriaisTochas = Raiz + "/Materiais/Tochas";
        public const string CaminhoTexChamaTocha = PastaMateriaisTochas + "/TexChamaTocha.png";
        public const string CaminhoTexFaiscaTocha = PastaMateriaisTochas + "/TexFaiscaTocha.png";
        public const string CaminhoMatChamaTocha = PastaMateriaisTochas + "/MatChamaTocha.mat";
        public const string CaminhoMatFaiscaTocha = PastaMateriaisTochas + "/MatFaiscaTocha.mat";

        [MenuItem("Jogo/Montar efeitos e partículas (P7)", priority = 45)]
        public static void Montar()
        {
            MontarEstacoes.GarantirPasta(PastaSpritesUI);
            MontarEstacoes.GarantirPasta(PastaTexturasParticulas);
            MontarEstacoes.GarantirPasta(PastaMateriaisParticulas);
            MontarEstacoes.GarantirPasta(PastaPrefabsEfeitos);
            MontarEstacoes.GarantirPasta(PastaResources);

            // 1. Sprite de vinheta de dano (256x256, branco + alfa suave para tingir com TemaUI.Perigo)
            GerarPng(CaminhoVinhetaDano, 256, 256, PixelsVinhetaDano(256, 256));

            // 2. Texturas leves de partículas (64x64)
            string caminhoNuvem = PastaTexturasParticulas + "/ParticulaNuvem.png";
            string caminhoFolha = PastaTexturasParticulas + "/ParticulaFolha.png";
            GerarPng(caminhoNuvem, 64, 64, PixelsParticulaNuvem(64, 64));
            GerarPng(caminhoFolha, 64, 64, PixelsParticulaFolha(64, 64));

            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            ConfigurarSpriteVinheta(CaminhoVinhetaDano);
            ConfigurarTexturaParticula(caminhoNuvem);
            ConfigurarTexturaParticula(caminhoFolha);

            Sprite spriteVinheta = AssetDatabase.LoadAssetAtPath<Sprite>(CaminhoVinhetaDano);
            Texture2D texNuvem = AssetDatabase.LoadAssetAtPath<Texture2D>(caminhoNuvem);
            Texture2D texFolha = AssetDatabase.LoadAssetAtPath<Texture2D>(caminhoFolha);

            // 3. Materiais URP Particles/Unlit leves (transparente, sem sombra, sem escrita no Z)
            Material matSuave = ObterMaterialParticula(PastaMateriaisParticulas + "/ParticulaSuave.mat", texNuvem);
            Material matFolha = ObterMaterialParticula(PastaMateriaisParticulas + "/ParticulaFolha.mat", texFolha);

            // 4. Prefabs de partículas montados no editor (nunca configurados em tempo de execução)
            GameObject fogo = CriarPrefabFogoGrelha(matSuave);
            GameObject fumaca = CriarPrefabFumacaGrelha(matSuave);
            GameObject vapor = CriarPrefabVaporPurificador(matSuave);
            GameObject folhas = CriarPrefabFolhasColeta(matFolha);

            // 5. Catálogo em Resources para o build incluir a vinheta e os prefabs
            var catalogo = AssetDatabase.LoadAssetAtPath<CatalogoEfeitos>(CaminhoCatalogo);
            if (catalogo == null)
            {
                catalogo = ScriptableObject.CreateInstance<CatalogoEfeitos>();
                AssetDatabase.CreateAsset(catalogo, CaminhoCatalogo);
            }
            catalogo.vinhetaDano = spriteVinheta;
            catalogo.fogoGrelha = fogo;
            catalogo.fumacaGrelha = fumaca;
            catalogo.vaporPurificador = vapor;
            catalogo.folhasColeta = folhas;
            EditorUtility.SetDirty(catalogo);

            // A2: mantém atualizados texturas e materiais leves de chama/faísca das tochas.
            GarantirMateriaisChamaTocha(out _, out _);

            AssetDatabase.SaveAssets();
            Debug.Log("[MontarEfeitos] Vinheta, 4 prefabs de partículas e CatalogoEfeitos montados com sucesso.");
        }

        // ---------- A2: Chama e faíscas leves de tocha / vela / lanterna ----------

        /// <summary>
        /// Garante as texturas pequenas (64×64 chama, 32×32 faísca) e os materiais leves
        /// <c>URP/Particles/Unlit</c> em <c>Materiais/Tochas/</c> usados por <see cref="MontarTochas"/>.
        /// </summary>
        public static void GarantirMateriaisChamaTocha(out Material matChama, out Material matFaisca)
        {
            MontarEstacoes.GarantirPasta(PastaMateriaisTochas);

            bool gerouChama = GerarPngSeAlterado(CaminhoTexChamaTocha, 64, 64, PixelsParticulaChamaTocha(64, 64));
            bool gerouFaisca = GerarPngSeAlterado(CaminhoTexFaiscaTocha, 32, 32, PixelsParticulaFaiscaTocha(32, 32));

            if (gerouChama || gerouFaisca)
                AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            if (gerouChama || AssetDatabase.LoadAssetAtPath<Texture2D>(CaminhoTexChamaTocha) == null)
                ConfigurarTexturaParticulaTamanho(CaminhoTexChamaTocha, 64);
            if (gerouFaisca || AssetDatabase.LoadAssetAtPath<Texture2D>(CaminhoTexFaiscaTocha) == null)
                ConfigurarTexturaParticulaTamanho(CaminhoTexFaiscaTocha, 32);

            Texture2D texChama = AssetDatabase.LoadAssetAtPath<Texture2D>(CaminhoTexChamaTocha);
            Texture2D texFaisca = AssetDatabase.LoadAssetAtPath<Texture2D>(CaminhoTexFaiscaTocha);

            // Chama em Alpha Blend para ler bem tanto ao meio-dia (boca da Caverna/Pirata) quanto no escuro e no perfil Baixo.
            matChama = ObterMaterialParticula(CaminhoMatChamaTocha, texChama);
            // Faíscas em Additive para brilhar como brasas sobre a chama e sobre a rocha escura.
            matFaisca = ObterMaterialParticulaAditivo(CaminhoMatFaiscaTocha, texFaisca);
        }

        /// <summary>
        /// Configura a chama principal de partículas (8–10 partículas por tocha; 4–5 em velas/lanternas),
        /// já com <see cref="ParticulasPorPerfil"/> (reduz 50% no Médio/Baixo) e <c>prewarm</c> ligado.
        /// </summary>
        public static ParticleSystem ConfigurarSistemaChamaTocha(GameObject objeto, Material matChama, bool pequena, bool naMao)
        {
            if (!objeto.TryGetComponent(out ParticleSystem ps)) ps = objeto.AddComponent<ParticleSystem>(); // sem "??": o nulo falso do Unity enganava o operador
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            ParticleSystem.MainModule principal = ps.main;
            principal.loop = true;
            principal.prewarm = true;
            principal.playOnAwake = true;
            principal.duration = 1.0f;
            principal.simulationSpace = ParticleSystemSimulationSpace.Local;
            principal.scalingMode = ParticleSystemScalingMode.Hierarchy;
            principal.startColor = new ParticleSystem.MinMaxGradient(
                new Color(1.00f, 0.98f, 0.90f, 0.94f),
                new Color(1.00f, 0.94f, 0.80f, 0.98f));

            if (pequena)
            {
                principal.startLifetime = new ParticleSystem.MinMaxCurve(0.28f, 0.40f);
                principal.startSpeed = new ParticleSystem.MinMaxCurve(0.15f, 0.26f);
                principal.startSize = new ParticleSystem.MinMaxCurve(0.075f, 0.12f);
                principal.startRotation = new ParticleSystem.MinMaxCurve(-0.14f, 0.14f);
                principal.gravityModifier = -0.14f;
                principal.maxParticles = 5;
            }
            else if (naMao)
            {
                principal.startLifetime = new ParticleSystem.MinMaxCurve(0.34f, 0.48f);
                principal.startSpeed = new ParticleSystem.MinMaxCurve(0.38f, 0.60f);
                principal.startSize = new ParticleSystem.MinMaxCurve(0.17f, 0.25f);
                principal.startRotation = new ParticleSystem.MinMaxCurve(-0.20f, 0.20f);
                principal.gravityModifier = -0.22f;
                principal.maxParticles = 9;
            }
            else
            {
                // 18 * ~0.48 s ≈ 8,6 partículas simultâneas (faixa alvo: 8–10 por tocha no Alto).
                principal.startLifetime = new ParticleSystem.MinMaxCurve(0.40f, 0.56f);
                principal.startSpeed = new ParticleSystem.MinMaxCurve(0.46f, 0.72f);
                principal.startSize = new ParticleSystem.MinMaxCurve(0.21f, 0.30f);
                principal.startRotation = new ParticleSystem.MinMaxCurve(-0.22f, 0.22f);
                principal.gravityModifier = -0.24f;
                principal.maxParticles = 10;
            }

            ParticleSystem.EmissionModule emissao = ps.emission;
            emissao.enabled = true;
            emissao.rateOverTime = pequena ? 12f : (naMao ? 20f : 18f);

            ParticleSystem.ShapeModule forma = ps.shape;
            forma.enabled = true;
            forma.shapeType = ParticleSystemShapeType.Cone;
            forma.angle = pequena ? 6f : 9f;
            forma.radius = pequena ? 0.012f : (naMao ? 0.032f : 0.042f);
            forma.rotation = new Vector3(-90f, 0f, 0f);

            ParticleSystem.ColorOverLifetimeModule cor = ps.colorOverLifetime;
            cor.enabled = true;
            var gradiente = new Gradient();
            gradiente.SetKeys(
                new[]
                {
                    new GradientColorKey(new Color(1.00f, 0.98f, 0.80f), 0.00f), // núcleo amarelo-branco
                    new GradientColorKey(new Color(1.00f, 0.74f, 0.18f), 0.26f), // amarelo-ouro
                    new GradientColorKey(new Color(0.98f, 0.36f, 0.07f), 0.62f), // laranja vivo
                    new GradientColorKey(new Color(0.70f, 0.09f, 0.02f), 1.00f), // vermelho sumindo
                },
                new[]
                {
                    new GradientAlphaKey(0.00f, 0.00f),
                    new GradientAlphaKey(0.96f, 0.12f),
                    new GradientAlphaKey(0.78f, 0.64f),
                    new GradientAlphaKey(0.00f, 1.00f),
                });
            cor.color = gradiente;

            ParticleSystem.SizeOverLifetimeModule tamanho = ps.sizeOverLifetime;
            tamanho.enabled = true;
            var curva = new AnimationCurve(
                new Keyframe(0.00f, 0.58f),
                new Keyframe(0.22f, 1.00f),
                new Keyframe(0.68f, 0.62f),
                new Keyframe(1.00f, 0.10f));
            tamanho.size = new ParticleSystem.MinMaxCurve(1f, curva);

            ParticleSystem.NoiseModule ruido = ps.noise;
            ruido.enabled = true;
            ruido.separateAxes = false;
            ruido.strength = pequena ? 0.04f : (naMao ? 0.09f : 0.12f);
            ruido.frequency = pequena ? 2.6f : 2.3f;
            ruido.scrollSpeed = 0.95f;
            ruido.quality = ParticleSystemNoiseQuality.Low;

            ConfigurarDesenhoParticula(objeto, matChama);
            if (!objeto.TryGetComponent(out ParticulasPorPerfil _))
                objeto.AddComponent<ParticulasPorPerfil>();
            return ps;
        }

        /// <summary>
        /// Configura 2–3 faíscas leves por tocha (com <see cref="ParticulasPorPerfil"/> e <c>prewarm</c>).
        /// </summary>
        public static ParticleSystem ConfigurarSistemaFaiscasTocha(GameObject objeto, Material matFaisca, bool naMao)
        {
            if (!objeto.TryGetComponent(out ParticleSystem ps)) ps = objeto.AddComponent<ParticleSystem>(); // sem "??": o nulo falso do Unity enganava o operador
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            ParticleSystem.MainModule principal = ps.main;
            principal.loop = true;
            principal.prewarm = true;
            principal.playOnAwake = true;
            principal.duration = 1.2f;
            principal.simulationSpace = ParticleSystemSimulationSpace.Local;
            principal.scalingMode = ParticleSystemScalingMode.Hierarchy;
            // 3.5 * ~0.72 s ≈ 2,5 faíscas simultâneas (faixa alvo: 2–3 por tocha no Alto).
            principal.startLifetime = new ParticleSystem.MinMaxCurve(0.55f, 0.90f);
            principal.startSpeed = naMao
                ? new ParticleSystem.MinMaxCurve(0.48f, 0.82f)
                : new ParticleSystem.MinMaxCurve(0.62f, 1.08f);
            principal.startSize = naMao
                ? new ParticleSystem.MinMaxCurve(0.026f, 0.045f)
                : new ParticleSystem.MinMaxCurve(0.034f, 0.058f);
            principal.startColor = new ParticleSystem.MinMaxGradient(
                new Color(1.00f, 0.96f, 0.65f, 1.0f),
                new Color(1.00f, 0.72f, 0.24f, 1.0f));
            principal.gravityModifier = -0.08f;
            principal.maxParticles = 3;

            ParticleSystem.EmissionModule emissao = ps.emission;
            emissao.enabled = true;
            emissao.rateOverTime = 3.5f;

            ParticleSystem.ShapeModule forma = ps.shape;
            forma.enabled = true;
            forma.shapeType = ParticleSystemShapeType.Cone;
            forma.angle = 24f;
            forma.radius = naMao ? 0.035f : 0.05f;
            forma.rotation = new Vector3(-90f, 0f, 0f);

            ParticleSystem.ColorOverLifetimeModule cor = ps.colorOverLifetime;
            cor.enabled = true;
            var gradiente = new Gradient();
            gradiente.SetKeys(
                new[]
                {
                    new GradientColorKey(new Color(1.00f, 0.95f, 0.56f), 0.00f),
                    new GradientColorKey(new Color(1.00f, 0.50f, 0.10f), 0.55f),
                    new GradientColorKey(new Color(0.78f, 0.14f, 0.02f), 1.00f),
                },
                new[]
                {
                    new GradientAlphaKey(0.00f, 0.00f),
                    new GradientAlphaKey(1.00f, 0.12f),
                    new GradientAlphaKey(0.85f, 0.68f),
                    new GradientAlphaKey(0.00f, 1.00f),
                });
            cor.color = gradiente;

            ParticleSystem.SizeOverLifetimeModule tamanho = ps.sizeOverLifetime;
            tamanho.enabled = true;
            tamanho.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1.0f, 1f, 0.22f));

            ParticleSystem.NoiseModule ruido = ps.noise;
            ruido.enabled = true;
            ruido.separateAxes = false;
            ruido.strength = naMao ? 0.14f : 0.22f;
            ruido.frequency = 1.9f;
            ruido.scrollSpeed = 0.9f;
            ruido.quality = ParticleSystemNoiseQuality.Low;

            ConfigurarDesenhoParticula(objeto, matFaisca);
            if (!objeto.TryGetComponent(out ParticulasPorPerfil _))
                objeto.AddComponent<ParticulasPorPerfil>();
            return ps;
        }

        // ---------- Prefabs de partículas (P7-03) ----------

        private static GameObject CriarPrefabFogoGrelha(Material material)
        {
            var objeto = new GameObject("FogoGrelha");
            var ps = objeto.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            ParticleSystem.MainModule principal = ps.main;
            principal.loop = true;
            principal.playOnAwake = false;
            principal.duration = 1f;
            principal.startLifetime = new ParticleSystem.MinMaxCurve(0.32f, 0.52f);
            principal.startSpeed = new ParticleSystem.MinMaxCurve(0.45f, 0.85f);
            principal.startSize = new ParticleSystem.MinMaxCurve(0.16f, 0.28f);
            principal.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            principal.startColor = new ParticleSystem.MinMaxGradient(
                new Color(1f, 0.88f, 0.32f, 0.92f),
                new Color(1f, 0.56f, 0.14f, 0.95f));
            principal.gravityModifier = -0.18f;
            principal.maxParticles = 14;
            principal.simulationSpace = ParticleSystemSimulationSpace.Local;

            ParticleSystem.EmissionModule emissao = ps.emission;
            emissao.enabled = true;
            emissao.rateOverTime = 14f;

            ParticleSystem.ShapeModule forma = ps.shape;
            forma.enabled = true;
            forma.shapeType = ParticleSystemShapeType.Cone;
            forma.angle = 12f;
            forma.radius = 0.13f;
            forma.rotation = new Vector3(-90f, 0f, 0f);

            ParticleSystem.ColorOverLifetimeModule cor = ps.colorOverLifetime;
            cor.enabled = true;
            var gradiente = new Gradient();
            gradiente.SetKeys(
                new[]
                {
                    new GradientColorKey(new Color(1f, 0.95f, 0.55f), 0f),
                    new GradientColorKey(new Color(1f, 0.52f, 0.12f), 0.48f),
                    new GradientColorKey(new Color(0.82f, 0.22f, 0.08f), 1f),
                },
                new[]
                {
                    new GradientAlphaKey(0f, 0f),
                    new GradientAlphaKey(0.95f, 0.16f),
                    new GradientAlphaKey(0.75f, 0.65f),
                    new GradientAlphaKey(0f, 1f),
                });
            cor.color = gradiente;

            ParticleSystem.SizeOverLifetimeModule tamanho = ps.sizeOverLifetime;
            tamanho.enabled = true;
            var curva = new AnimationCurve(
                new Keyframe(0f, 0.55f),
                new Keyframe(0.28f, 1f),
                new Keyframe(1f, 0.18f));
            tamanho.size = new ParticleSystem.MinMaxCurve(1f, curva);

            ConfigurarDesenhoParticula(objeto, material);
            return SalvarPrefab(objeto, CaminhoFogoGrelha);
        }

        private static GameObject CriarPrefabFumacaGrelha(Material material)
        {
            var objeto = new GameObject("FumacaGrelha");
            var ps = objeto.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            ParticleSystem.MainModule principal = ps.main;
            principal.loop = true;
            principal.playOnAwake = false;
            principal.duration = 2f;
            principal.startLifetime = new ParticleSystem.MinMaxCurve(1.4f, 2.1f);
            principal.startSpeed = new ParticleSystem.MinMaxCurve(0.45f, 0.72f);
            principal.startSize = new ParticleSystem.MinMaxCurve(0.18f, 0.30f);
            principal.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            principal.startColor = new ParticleSystem.MinMaxGradient(
                new Color(0.72f, 0.70f, 0.68f, 0.42f),
                new Color(0.54f, 0.52f, 0.52f, 0.55f));
            principal.gravityModifier = -0.05f;
            principal.maxParticles = 12;
            principal.simulationSpace = ParticleSystemSimulationSpace.World;

            ParticleSystem.EmissionModule emissao = ps.emission;
            emissao.enabled = true;
            emissao.rateOverTime = 4.5f;

            ParticleSystem.ShapeModule forma = ps.shape;
            forma.enabled = true;
            forma.shapeType = ParticleSystemShapeType.Cone;
            forma.angle = 16f;
            forma.radius = 0.12f;
            forma.rotation = new Vector3(-90f, 0f, 0f);

            ParticleSystem.ColorOverLifetimeModule cor = ps.colorOverLifetime;
            cor.enabled = true;
            var gradiente = new Gradient();
            gradiente.SetKeys(
                new[]
                {
                    new GradientColorKey(new Color(0.78f, 0.76f, 0.74f), 0f),
                    new GradientColorKey(new Color(0.90f, 0.90f, 0.90f), 1f),
                },
                new[]
                {
                    new GradientAlphaKey(0f, 0f),
                    new GradientAlphaKey(0.55f, 0.22f),
                    new GradientAlphaKey(0.35f, 0.68f),
                    new GradientAlphaKey(0f, 1f),
                });
            cor.color = gradiente;

            ParticleSystem.SizeOverLifetimeModule tamanho = ps.sizeOverLifetime;
            tamanho.enabled = true;
            tamanho.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.6f, 1f, 2.0f));

            ParticleSystem.RotationOverLifetimeModule giro = ps.rotationOverLifetime;
            giro.enabled = true;
            giro.z = new ParticleSystem.MinMaxCurve(-0.45f, 0.45f);

            ConfigurarDesenhoParticula(objeto, material);
            return SalvarPrefab(objeto, CaminhoFumacaGrelha);
        }

        private static GameObject CriarPrefabVaporPurificador(Material material)
        {
            var objeto = new GameObject("VaporPurificador");
            var ps = objeto.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            ParticleSystem.MainModule principal = ps.main;
            principal.loop = true;
            principal.playOnAwake = false;
            principal.duration = 2f;
            principal.startLifetime = new ParticleSystem.MinMaxCurve(1.1f, 1.7f);
            principal.startSpeed = new ParticleSystem.MinMaxCurve(0.32f, 0.55f);
            principal.startSize = new ParticleSystem.MinMaxCurve(0.14f, 0.24f);
            principal.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            principal.startColor = new ParticleSystem.MinMaxGradient(
                new Color(0.92f, 0.98f, 1f, 0.36f),
                new Color(1f, 1f, 1f, 0.50f));
            principal.gravityModifier = -0.04f;
            principal.maxParticles = 12;
            principal.simulationSpace = ParticleSystemSimulationSpace.World;

            ParticleSystem.EmissionModule emissao = ps.emission;
            emissao.enabled = true;
            emissao.rateOverTime = 5.5f;

            ParticleSystem.ShapeModule forma = ps.shape;
            forma.enabled = true;
            forma.shapeType = ParticleSystemShapeType.Cone;
            forma.angle = 14f;
            forma.radius = 0.14f;
            forma.rotation = new Vector3(-90f, 0f, 0f);

            ParticleSystem.ColorOverLifetimeModule cor = ps.colorOverLifetime;
            cor.enabled = true;
            var gradiente = new Gradient();
            gradiente.SetKeys(
                new[]
                {
                    new GradientColorKey(new Color(0.94f, 0.99f, 1f), 0f),
                    new GradientColorKey(Color.white, 1f),
                },
                new[]
                {
                    new GradientAlphaKey(0f, 0f),
                    new GradientAlphaKey(0.55f, 0.20f),
                    new GradientAlphaKey(0.32f, 0.65f),
                    new GradientAlphaKey(0f, 1f),
                });
            cor.color = gradiente;

            ParticleSystem.SizeOverLifetimeModule tamanho = ps.sizeOverLifetime;
            tamanho.enabled = true;
            tamanho.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.65f, 1f, 1.85f));

            ParticleSystem.RotationOverLifetimeModule giro = ps.rotationOverLifetime;
            giro.enabled = true;
            giro.z = new ParticleSystem.MinMaxCurve(-0.35f, 0.35f);

            ConfigurarDesenhoParticula(objeto, material);
            return SalvarPrefab(objeto, CaminhoVaporPurificador);
        }

        private static GameObject CriarPrefabFolhasColeta(Material material)
        {
            var objeto = new GameObject("FolhasColeta");
            var ps = objeto.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            ParticleSystem.MainModule principal = ps.main;
            principal.loop = false;
            principal.playOnAwake = false;
            principal.duration = 1f;
            principal.startLifetime = new ParticleSystem.MinMaxCurve(0.55f, 0.95f);
            principal.startSpeed = new ParticleSystem.MinMaxCurve(1.1f, 2.2f);
            principal.startSize = new ParticleSystem.MinMaxCurve(0.11f, 0.19f);
            principal.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            principal.startColor = new ParticleSystem.MinMaxGradient(
                new Color(0.30f, 0.68f, 0.24f, 1f),
                new Color(0.52f, 0.82f, 0.30f, 1f));
            principal.gravityModifier = 0.35f;
            principal.maxParticles = 32;
            principal.simulationSpace = ParticleSystemSimulationSpace.World;

            ParticleSystem.EmissionModule emissao = ps.emission;
            emissao.enabled = false; // só Emit() sob demanda via EfeitosColeta

            ParticleSystem.ShapeModule forma = ps.shape;
            forma.enabled = true;
            forma.shapeType = ParticleSystemShapeType.Cone;
            forma.angle = 48f;
            forma.radius = 0.16f;
            forma.rotation = new Vector3(-90f, 0f, 0f);

            ParticleSystem.ColorOverLifetimeModule cor = ps.colorOverLifetime;
            cor.enabled = true;
            var gradiente = new Gradient();
            gradiente.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[]
                {
                    new GradientAlphaKey(1f, 0f),
                    new GradientAlphaKey(1f, 0.65f),
                    new GradientAlphaKey(0f, 1f),
                });
            cor.color = gradiente;

            ParticleSystem.SizeOverLifetimeModule tamanho = ps.sizeOverLifetime;
            tamanho.enabled = true;
            tamanho.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0.55f));

            ParticleSystem.RotationOverLifetimeModule giro = ps.rotationOverLifetime;
            giro.enabled = true;
            giro.z = new ParticleSystem.MinMaxCurve(-3.5f, 3.5f);

            ParticleSystem.LimitVelocityOverLifetimeModule freio = ps.limitVelocityOverLifetime;
            freio.enabled = true;
            freio.dampen = 0.12f;
            freio.limit = 1.4f;

            ConfigurarDesenhoParticula(objeto, material);
            objeto.AddComponent<EfeitosColeta>();
            return SalvarPrefab(objeto, CaminhoFolhasColeta);
        }

        private static void ConfigurarDesenhoParticula(GameObject objeto, Material material)
        {
            var desenho = objeto.GetComponent<ParticleSystemRenderer>();
            desenho.renderMode = ParticleSystemRenderMode.Billboard;
            desenho.shadowCastingMode = ShadowCastingMode.Off;
            desenho.receiveShadows = false;
            desenho.sharedMaterial = material;
        }

        private static GameObject SalvarPrefab(GameObject temporario, string caminho)
        {
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(temporario, caminho);
            Object.DestroyImmediate(temporario);
            return prefab;
        }

        // ---------- Material URP Particles/Unlit ----------

        private static Material ObterMaterialParticula(string caminho, Texture2D textura)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            var material = AssetDatabase.LoadAssetAtPath<Material>(caminho);
            if (material == null)
            {
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, caminho);
            }
            else if (shader != null && material.shader != shader)
            {
                material.shader = shader;
            }

            material.SetFloat("_Surface", 1f);
            material.SetFloat("_Blend", 0f);
            material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            material.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            material.SetFloat("_ZWrite", 0f);
            material.SetOverrideTag("RenderType", "Transparent");
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.renderQueue = (int)RenderQueue.Transparent;
            material.SetColor("_BaseColor", Color.white);
            material.SetTexture("_BaseMap", textura);
            EditorUtility.SetDirty(material);
            return material;
        }

        private static Material ObterMaterialParticulaAditivo(string caminho, Texture2D textura)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            var material = AssetDatabase.LoadAssetAtPath<Material>(caminho);
            if (material == null)
            {
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, caminho);
            }
            else if (shader != null && material.shader != shader)
            {
                material.shader = shader;
            }

            material.SetFloat("_Surface", 1f);
            material.SetFloat("_Blend", 2f); // Additive
            material.SetFloat("_ColorMode", 0f);
            material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            material.SetFloat("_DstBlend", (float)BlendMode.One);
            material.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            material.SetFloat("_DstBlendAlpha", (float)BlendMode.One);
            material.SetFloat("_ZWrite", 0f);
            material.SetOverrideTag("RenderType", "Transparent");
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            material.DisableKeyword("_ALPHAMODULATE_ON");
            material.renderQueue = (int)RenderQueue.Transparent;
            material.SetColor("_BaseColor", Color.white);
            material.SetTexture("_BaseMap", textura);
            EditorUtility.SetDirty(material);
            return material;
        }

        // ---------- Geradores de PNG (determinísticos) ----------

        /// <summary>
        /// Vinheta de dano (256x256): centro totalmente limpo, bordas e cantos preenchidos com
        /// degradê suave e leve variação orgânica. Branco no RGB para tingir com TemaUI.Perigo.
        /// </summary>
        private static Color32[] PixelsVinhetaDano(int largura, int altura)
        {
            var pixels = new Color32[largura * altura];
            float invMeiaL = 2f / largura;
            float invMeiaA = 2f / altura;

            for (int y = 0; y < altura; y++)
            {
                float ny = (y + 0.5f) * invMeiaA - 1f;
                int linha = y * largura;

                for (int x = 0; x < largura; x++)
                {
                    float nx = (x + 0.5f) * invMeiaL - 1f;

                    float radial = Mathf.Sqrt(nx * nx + ny * ny);
                    float borda = Mathf.Max(Mathf.Abs(nx), Mathf.Abs(ny));
                    // Mistura caixa + elipse: todas as 4 bordas da tela ficam vermelhas mesmo em 21:9.
                    float dist = Mathf.Lerp(borda, radial, 0.45f);

                    // Leve irregularidade pictórica para fugir de um degradê digital duro.
                    float angulo = Mathf.Atan2(ny, nx);
                    float onda = Mathf.Sin(angulo * 5f + 0.8f) * 0.025f
                               + Mathf.Cos(angulo * 9f - 1.3f) * 0.015f;

                    float t = SmoothStep(0.46f, 1.08f, dist + onda);
                    float alfa = Mathf.Clamp01(t * t * 0.96f);
                    pixels[linha + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(alfa * 255f));
                }
            }
            return pixels;
        }

        /// <summary>Bolinha/nuvem macia estilizada para fogo, fumaça e vapor (64x64).</summary>
        private static Color32[] PixelsParticulaNuvem(int largura, int altura)
        {
            var pixels = new Color32[largura * altura];
            float invMeiaL = 2f / largura;
            float invMeiaA = 2f / altura;

            for (int y = 0; y < altura; y++)
            {
                float ny = (y + 0.5f) * invMeiaA - 1f;
                int linha = y * largura;

                for (int x = 0; x < largura; x++)
                {
                    float nx = (x + 0.5f) * invMeiaL - 1f;
                    float r = Mathf.Sqrt(nx * nx + ny * ny);
                    float angulo = Mathf.Atan2(ny, nx);
                    float lobo = Mathf.Sin(angulo * 3f + 0.4f) * 0.06f + Mathf.Cos(angulo * 5f - 0.9f) * 0.04f;
                    float alfa = 1f - SmoothStep(0.18f, 0.92f + lobo, r);
                    alfa *= alfa;
                    pixels[linha + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(Mathf.Clamp01(alfa) * 255f));
                }
            }
            return pixels;
        }

        /// <summary>Silhueta estilizada de folha (64x64) com leve nervura central.</summary>
        private static Color32[] PixelsParticulaFolha(int largura, int altura)
        {
            var pixels = new Color32[largura * altura];
            float invMeiaL = 2f / largura;
            float invMeiaA = 2f / altura;

            for (int y = 0; y < altura; y++)
            {
                float ny = (y + 0.5f) * invMeiaA - 1f; // -1 base, +1 ponta
                int linha = y * largura;

                for (int x = 0; x < largura; x++)
                {
                    float nx = (x + 0.5f) * invMeiaL - 1f;

                    // Curva suave de folha alongada
                    float t = Mathf.Clamp01((ny + 0.88f) / 1.76f);
                    float larguraFolha = Mathf.Sin(t * Mathf.PI) * Mathf.Lerp(0.56f, 0.38f, t);
                    float curva = Mathf.Sin(t * Mathf.PI) * 0.08f;
                    float distX = Mathf.Abs(nx - curva) - larguraFolha;
                    float distY = Mathf.Abs(ny) - 0.88f;
                    float fora = Mathf.Max(distX, distY);

                    float alfa = 1f - SmoothStep(-0.07f, 0.07f, fora);

                    // Nervura central discreta (mais clara no meio, levemente mais escura nas bordas)
                    float nervura = 1f - SmoothStep(0f, 0.09f, Mathf.Abs(nx - curva));
                    float brilho = Mathf.Clamp01(0.84f + nervura * 0.16f - Mathf.Clamp01(t - 0.5f) * 0.08f);
                    byte rgb = (byte)Mathf.RoundToInt(brilho * 255f);
                    byte a = (byte)Mathf.RoundToInt(Mathf.Clamp01(alfa) * 255f);
                    pixels[linha + x] = new Color32(rgb, rgb, rgb, a);
                }
            }
            return pixels;
        }

        /// <summary>Gota/língua de fogo macia e estilizada para a chama da tocha (64×64, branco no RGB).</summary>
        private static Color32[] PixelsParticulaChamaTocha(int largura, int altura)
        {
            var pixels = new Color32[largura * altura];
            float invMeiaL = 2f / largura;
            float invMeiaA = 2f / altura;

            for (int y = 0; y < altura; y++)
            {
                float ny = (y + 0.5f) * invMeiaA - 1f; // -1 base, +1 ponta
                int linha = y * largura;

                // Altura normalizada [0..1] da base (-0.82) até a ponta (+0.88).
                float h = Mathf.Clamp01((ny + 0.82f) / 1.70f);
                // Largura da língua: cheia perto da base, afinando em ponta macia no topo.
                float larguraH = Mathf.Lerp(0.70f, 0.08f, Mathf.Pow(h, 0.85f)) * Mathf.Sin(Mathf.Clamp01(h) * Mathf.PI * 0.92f + 0.14f);
                float desvio = Mathf.Sin(h * Mathf.PI * 1.6f) * 0.04f;

                for (int x = 0; x < largura; x++)
                {
                    float nx = (x + 0.5f) * invMeiaL - 1f;
                    float dx = (nx - desvio) / Mathf.Max(0.06f, larguraH);
                    float dy = (ny + 0.05f) / 0.86f;
                    float dist = Mathf.Sqrt(dx * dx + dy * dy * 0.65f);

                    float corteBase = SmoothStep(-0.88f, -0.52f, ny);
                    float corteTopo = 1f - SmoothStep(0.58f, 0.92f, ny);
                    float corpo = (1f - SmoothStep(0.16f, 1.02f, dist)) * corteBase * corteTopo;

                    // Núcleo um pouco mais denso perto da base da chama.
                    float rNucleo = Mathf.Sqrt(nx * nx * 2.2f + (ny + 0.24f) * (ny + 0.24f) * 1.8f);
                    float nucleo = (1f - SmoothStep(0.0f, 0.68f, rNucleo)) * 0.35f;

                    float alfa = Mathf.Clamp01(corpo * corpo * 0.92f + nucleo * corpo);
                    pixels[linha + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(alfa * 255f));
                }
            }
            return pixels;
        }

        /// <summary>Faísca/brasa pequena e brilhante com queda radial macia (32×32).</summary>
        private static Color32[] PixelsParticulaFaiscaTocha(int largura, int altura)
        {
            var pixels = new Color32[largura * altura];
            float invMeiaL = 2f / largura;
            float invMeiaA = 2f / altura;

            for (int y = 0; y < altura; y++)
            {
                float ny = (y + 0.5f) * invMeiaA - 1f;
                int linha = y * largura;

                for (int x = 0; x < largura; x++)
                {
                    float nx = (x + 0.5f) * invMeiaL - 1f;
                    float r = Mathf.Sqrt(nx * nx + ny * ny);
                    float borda = Mathf.Clamp01(1f - r);
                    float nucleo = Mathf.Exp(-r * r * 7.5f) * borda;
                    float halo = borda * borda;
                    float alfa = Mathf.Clamp01(nucleo * 0.72f + halo * 0.28f);
                    pixels[linha + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(alfa * 255f));
                }
            }
            return pixels;
        }

        private static bool GerarPngSeAlterado(string caminhoAsset, int largura, int altura, Color32[] pixels)
        {
            string caminhoRelativo = caminhoAsset.Substring("Assets/".Length);
            string caminhoDisco = Path.Combine(Application.dataPath, caminhoRelativo);
            string dir = Path.GetDirectoryName(caminhoDisco);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);

            var textura = new Texture2D(largura, altura, TextureFormat.RGBA32, mipChain: false, linear: false);
            byte[] novosBytes;
            try
            {
                textura.SetPixels32(pixels);
                textura.Apply(updateMipmaps: false, makeNoLongerReadable: false);
                novosBytes = textura.EncodeToPNG();
            }
            finally
            {
                Object.DestroyImmediate(textura);
            }

            if (File.Exists(caminhoDisco))
            {
                byte[] antigos = File.ReadAllBytes(caminhoDisco);
                if (antigos.Length == novosBytes.Length)
                {
                    bool igual = true;
                    for (int i = 0; i < antigos.Length; i++)
                    {
                        if (antigos[i] != novosBytes[i]) { igual = false; break; }
                    }
                    if (igual) return false;
                }
            }

            File.WriteAllBytes(caminhoDisco, novosBytes);
            return true;
        }

        private static void ConfigurarTexturaParticulaTamanho(string caminhoAsset, int maxTamanho)
        {
            var importador = AssetImporter.GetAtPath(caminhoAsset) as TextureImporter;
            if (importador == null)
            {
                AssetDatabase.ImportAsset(caminhoAsset, ImportAssetOptions.ForceSynchronousImport | ImportAssetOptions.ForceUpdate);
                importador = AssetImporter.GetAtPath(caminhoAsset) as TextureImporter;
            }
            if (importador == null) return;

            importador.textureType = TextureImporterType.Default;
            importador.sRGBTexture = true;
            importador.alphaSource = TextureImporterAlphaSource.FromInput;
            importador.alphaIsTransparency = true;
            importador.mipmapEnabled = true;
            importador.filterMode = FilterMode.Bilinear;
            importador.wrapMode = TextureWrapMode.Clamp;
            importador.maxTextureSize = maxTamanho;
            importador.textureCompression = TextureImporterCompression.Compressed;

            TextureImporterPlatformSettings android = importador.GetPlatformTextureSettings("Android");
            android.overridden = true;
            android.maxTextureSize = maxTamanho;
            android.format = TextureImporterFormat.ASTC_6x6;
            importador.SetPlatformTextureSettings(android);

            importador.SaveAndReimport();
        }

        private static void GerarPng(string caminhoAsset, int largura, int altura, Color32[] pixels)
        {
            string caminhoRelativo = caminhoAsset.Substring("Assets/".Length);
            string caminhoDisco = Path.Combine(Application.dataPath, caminhoRelativo);
            Directory.CreateDirectory(Path.GetDirectoryName(caminhoDisco));

            var textura = new Texture2D(largura, altura, TextureFormat.RGBA32, mipChain: false, linear: false);
            try
            {
                textura.SetPixels32(pixels);
                textura.Apply(updateMipmaps: false, makeNoLongerReadable: false);
                File.WriteAllBytes(caminhoDisco, textura.EncodeToPNG());
            }
            finally
            {
                Object.DestroyImmediate(textura);
            }
        }

        private static void ConfigurarSpriteVinheta(string caminhoAsset)
        {
            var importador = AssetImporter.GetAtPath(caminhoAsset) as TextureImporter;
            if (importador == null)
            {
                AssetDatabase.ImportAsset(caminhoAsset, ImportAssetOptions.ForceSynchronousImport | ImportAssetOptions.ForceUpdate);
                importador = AssetImporter.GetAtPath(caminhoAsset) as TextureImporter;
            }
            if (importador == null) return;

            importador.textureType = TextureImporterType.Sprite;
            importador.spriteImportMode = SpriteImportMode.Single;
            importador.spritePixelsPerUnit = 100f;
            importador.spriteBorder = Vector4.zero;

            var configs = new TextureImporterSettings();
            importador.ReadTextureSettings(configs);
            configs.spriteMeshType = SpriteMeshType.FullRect;
            configs.spriteGenerateFallbackPhysicsShape = false;
            importador.SetTextureSettings(configs);

            importador.sRGBTexture = true;
            importador.alphaSource = TextureImporterAlphaSource.FromInput;
            importador.alphaIsTransparency = true;
            importador.mipmapEnabled = false;
            importador.filterMode = FilterMode.Bilinear;
            importador.wrapMode = TextureWrapMode.Clamp;
            importador.maxTextureSize = 256;
            importador.textureCompression = TextureImporterCompression.Uncompressed;

            TextureImporterPlatformSettings android = importador.GetPlatformTextureSettings("Android");
            android.overridden = true;
            android.maxTextureSize = 256;
            android.format = TextureImporterFormat.RGBA32;
            android.textureCompression = TextureImporterCompression.Uncompressed;
            importador.SetPlatformTextureSettings(android);

            importador.SaveAndReimport();
        }

        private static void ConfigurarTexturaParticula(string caminhoAsset)
        {
            var importador = AssetImporter.GetAtPath(caminhoAsset) as TextureImporter;
            if (importador == null)
            {
                AssetDatabase.ImportAsset(caminhoAsset, ImportAssetOptions.ForceSynchronousImport | ImportAssetOptions.ForceUpdate);
                importador = AssetImporter.GetAtPath(caminhoAsset) as TextureImporter;
            }
            if (importador == null) return;

            importador.textureType = TextureImporterType.Default;
            importador.sRGBTexture = true;
            importador.alphaSource = TextureImporterAlphaSource.FromInput;
            importador.alphaIsTransparency = true;
            importador.mipmapEnabled = true;
            importador.filterMode = FilterMode.Bilinear;
            importador.wrapMode = TextureWrapMode.Clamp;
            importador.maxTextureSize = 64;
            importador.textureCompression = TextureImporterCompression.Compressed;

            TextureImporterPlatformSettings android = importador.GetPlatformTextureSettings("Android");
            android.overridden = true;
            android.maxTextureSize = 64;
            android.format = TextureImporterFormat.ASTC_6x6;
            importador.SetPlatformTextureSettings(android);

            importador.SaveAndReimport();
        }

        private static float SmoothStep(float borda0, float borda1, float x)
        {
            float t = Mathf.Clamp01((x - borda0) / (borda1 - borda0));
            return t * t * (3f - 2f * t);
        }
    }
}

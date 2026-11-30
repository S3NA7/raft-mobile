using System;
using System.Collections.Generic;
using System.IO;
using Jogo.Audio;
using Jogo.Combate;
using Jogo.Core;
using Jogo.Inimigos.Piratas;
using Jogo.Itens;
using Jogo.Mundo;
using Jogo.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace Jogo.Ferramentas
{
    /// <summary>
    /// Fase E9 — Navio pirata tier 1 (GDD seções 0.2, 11 e 25):
    /// Editor determinístico e compatível com batchmode que gera:
    /// 1. Definição <c>Resources/Piratas/navio_tier1.asset</c>;
    /// 2. Prefabs de pool <c>BalaCanhaoPirata</c>, <c>AnelImpacto</c>, <c>FumacaCanhao</c> e <c>BolhasNavio</c>;
    /// 3. Prefab completo <c>Resources/Piratas/NavioPirata_T1.prefab</c> com CorpoFlutuante, PlataformaNavio
    ///    (pisos/amuradas em caixas desligadas + 2 pontos de subida nas escadas), colisor sólido do casco,
    ///    4 pontos fracos (2 canhões na proa, mastro com vela/bandeiras, leme), prancha e 3 containers de saque;
    /// 4. Receita <c>Resources/Receitas/receita_canhao.asset</c> (precisaBlueprint = true) e eventos de áudio vazios.
    ///
    /// Uso pelo terminal:
    ///   ferramentas\rodar-no-unity.ps1 -Metodo Jogo.Ferramentas.MontarNavio.Montar
    /// </summary>
    public static partial class MontarNavio
    {
        private const string Marca = "[MontarNavio]";
        private const string Raiz = "Assets/_Projeto";
        private const string PastaModelos = Raiz + "/Modelos/Navio/";
        private const string PastaModelosCombinados = Raiz + "/Modelos/Navio/Combinados";
        private const string PastaRecursos = Raiz + "/Resources/";
        private const string PastaPiratas = PastaRecursos + "Piratas/";
        private const string PastaMateriais = Raiz + "/Materiais/Piratas/";
        private const string PastaAudio = PastaRecursos + "Audio/";
        private const string PastaReceitas = PastaRecursos + "Receitas/";

        private static readonly string[] ModelosFbx =
        {
            "NavioPequeno_Casco",
            "NavioPequeno_Mastro",
            "NavioPequeno_Vela",
            "NavioPequeno_VelaRasgada",
            "NavioPequeno_Leme",
            "NavioPequeno_LemeQuebrado",
            "CanhaoNavio",
            "CanhaoNavioQuebrado",
            "BandeiraPirata",
            "BandeiraBranca",
            "EscadaCorda",
            "Prancha",
            "BauNavio_Base",
            "BauNavio_Tampa",
            "BarrilNavio",
            "CaixoteNavio",
            "BalaCanhao",
            "AnelImpacto",
        };

        private static readonly string[] EventosAudioNavio =
        {
            "navio_sino",
            "canhao_pavio",
            "canhao_tiro",
            "canhao_impacto",
            "madeira_quebra",
            "navio_rendido",
            "navio_afunda",
            "bau_abre",
        };

        [MenuItem("Jogo/Montar navio pirata (E9)", priority = 55)]
        public static void Montar()
        {
            if (Application.isPlaying)
                throw new InvalidOperationException($"{Marca} Saia do modo Play antes de montar o navio.");

            Directory.CreateDirectory(PastaPiratas);
            Directory.CreateDirectory(PastaMateriais);
            Directory.CreateDirectory(PastaAudio);
            Directory.CreateDirectory(PastaReceitas);
            AssetDatabase.Refresh();

            ConfigurarImportadoresFbx();
            ImportarPacotesCC0.GarantirImportados();
            ImportarPacotesKayKit.GarantirImportados();
            MontarTochas.GarantirPrefabs();
            GarantirAtivosKenneyNavio();

            Material matCascoT1 = ObterMaterialCascoTier1();
            Material matCascoT2 = ObterMaterialCascoTier2();
            Material matKenney = ObterMaterialNavioKenney();
            Material matMadeiraConves = ObterMaterialMadeiraConves(matKenney);
            Material matKayKit = ObterMaterialKayKitPirata(matKenney);
            Material matAnel = ObterMaterialAnelImpacto();
            Material matAnelBorda = ObterMaterialAnelBorda();
            Material matAnelPreenchimento = ObterMaterialAnelPreenchimento();
            Material matDestaqueAbordagem = ObterMaterialDestaqueAbordagem();
            MalhasKenneyNavio malhasKenney = PrepararMalhasKenneyNavio();

            GarantirDefinicaoTier1();
            GarantirDefinicaoTier2();
            GarantirReceitaCanhao();
            GarantirEventosAudio();

            MontarPrefabBala(matKenney);
            MontarPrefabAnel(matAnel, matAnelBorda, matAnelPreenchimento);
            MontarPrefabParticula("FumacaCanhao", new Color(0.86f, 0.84f, 0.80f, 0.75f), 0.35f, 1.8f, 0.65f, 8);
            MontarPrefabParticula("BolhasNavio", new Color(0.84f, 0.96f, 1.0f, 0.80f), 0.22f, 2.2f, 0.90f, 10);
            MontarPrefabFumacaDano();
            MontarPrefabNavioTier1(matCascoT1, matKenney, matMadeiraConves, matKayKit, matDestaqueAbordagem, malhasKenney);
            MontarPrefabNavioTier2(matCascoT2, matKenney, matMadeiraConves, matKayKit, matDestaqueAbordagem, malhasKenney); // E11 + A4 + A7

            AssetDatabase.SaveAssets();
            Debug.Log($"{Marca} Navios piratas T1/T2 (A8-06: casco + convés em tábuas MadeiraJangada, faixa molhada, frisos dourado/vermelho, contorno popa, portinholas com canhões Kenney + A7 KayKit + tochas), definições, prefabs de pool e receita do canhão montados em {PastaPiratas}.");
        }

        // ---------- Assets de dados ----------

        private static void GarantirDefinicaoTier1()
        {
            string caminho = PastaPiratas + "navio_tier1.asset";
            var def = AssetDatabase.LoadAssetAtPath<NavioPirataDefinicao>(caminho);
            if (def == null)
            {
                def = ScriptableObject.CreateInstance<NavioPirataDefinicao>();
                def.AplicarPadraoTier1();
                AssetDatabase.CreateAsset(def, caminho);
            }
            else if (def.tabelaLoot == null || def.tabelaLoot.Length == 0)
            {
                def.AplicarPadraoTier1();
            }
            EditorUtility.SetDirty(def);
        }

        private static void GarantirReceitaCanhao()
        {
            string caminho = PastaReceitas + "receita_canhao.asset";
            var receita = AssetDatabase.LoadAssetAtPath<ReceitaDefinicao>(caminho);
            if (receita == null)
            {
                receita = ScriptableObject.CreateInstance<ReceitaDefinicao>();
                AssetDatabase.CreateAsset(receita, caminho);
            }
            receita.resultado = LogicaLootNavio.IdReceitaCanhao;
            receita.quantidade = 1;
            receita.ordem = 50;
            receita.precisaBlueprint = true;
            receita.ingredientes = new[]
            {
                new Ingrediente("tabua", 8),
                new Ingrediente("peca_motor", 6),
                new Ingrediente("corda", 4),
            };
            EditorUtility.SetDirty(receita);
        }

        private static void GarantirEventosAudio()
        {
            for (int i = 0; i < EventosAudioNavio.Length; i++)
            {
                string caminho = PastaAudio + EventosAudioNavio[i] + ".asset";
                if (AssetDatabase.LoadAssetAtPath<EventoAudio>(caminho) != null) continue;
                var ev = ScriptableObject.CreateInstance<EventoAudio>();
                AssetDatabase.CreateAsset(ev, caminho);
            }
        }

        // ---------- Prefabs de pool ----------

        private static void MontarPrefabBala(Material matKenney)
        {
            var raiz = new GameObject("BalaCanhaoPirata");
            try
            {
                GameObject visual = InstanciarKenneyNormalizadoUniforme(
                    "cannon-ball", raiz.transform, "Visual", matKenney,
                    alvo: 0.34f, usarAlturaY: false, new Vector3(0f, -0.17f, 0f), Vector3.zero, sombra: false);
                if (visual == null)
                {
                    visual = InstanciarFbxOuPlaceholder("BalaCanhao", matKenney, Vector3.one * 0.30f, sombra: false, esfera: true);
                    visual.transform.SetParent(raiz.transform, false);
                }
                raiz.AddComponent<BalaCanhaoPirata>();
                SalvarPrefab(raiz, PastaPiratas + "BalaCanhaoPirata.prefab");
            }
            finally { Object.DestroyImmediate(raiz); }
        }

        private static void MontarPrefabAnel(Material matAnel, Material matBorda, Material matPreenchimento)
        {
            Mesh malhaBorda = ObterMalhaAnelPlano(PastaMateriais + "MalhaBordaAnelImpacto.asset", "MalhaBordaAnelImpacto", 0.79f, 1.09f, 28);
            Mesh malhaAro = ObterMalhaAnelPlano(PastaMateriais + "MalhaAroAnelImpacto.asset", "MalhaAroAnelImpacto", 0.86f, 1.01f, 28);
            Mesh malhaDisco = ObterMalhaDiscoPlano(PastaMateriais + "MalhaDiscoImpacto.asset", "MalhaDiscoImpacto", 0.86f, 28);

            var raiz = new GameObject("AnelImpacto");
            try
            {
                MeshRenderer rBorda = CriarCamadaMalha(raiz.transform, "BordaEscura", malhaBorda, matBorda, new Vector3(0f, 0.000f, 0f));
                MeshRenderer rDisco = CriarCamadaMalha(raiz.transform, "Preenchimento", malhaDisco, matPreenchimento, new Vector3(0f, 0.018f, 0f));
                MeshRenderer rAro = CriarCamadaMalha(raiz.transform, "AroExterno", malhaAro, matAnel, new Vector3(0f, 0.036f, 0f));

                var anel = raiz.AddComponent<AnelImpactoNavio>();
                anel.ConfigurarPrefab(rAro, rBorda, rDisco.transform, rDisco);
                SalvarPrefab(raiz, PastaPiratas + "AnelImpacto.prefab");
            }
            finally { Object.DestroyImmediate(raiz); }
        }

        private static void MontarPrefabFumacaDano()
        {
            var raiz = new GameObject("FumacaDanoNavio");
            try
            {
                var p = raiz.AddComponent<ParticleSystem>();
                p.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

                var main = p.main;
                main.loop = true;
                main.playOnAwake = false;
                main.duration = 2.0f;
                main.startLifetime = new ParticleSystem.MinMaxCurve(1.6f, 2.4f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(0.85f, 1.35f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.32f, 0.52f);
                main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
                main.startColor = new ParticleSystem.MinMaxGradient(
                    new Color(0.56f, 0.55f, 0.54f, 0.54f),
                    new Color(0.36f, 0.36f, 0.38f, 0.66f));
                main.gravityModifier = -0.10f;
                main.maxParticles = 10; // M2-02: <= 12 partículas simultâneas por emissor
                main.simulationSpace = ParticleSystemSimulationSpace.World;

                var emissao = p.emission;
                emissao.enabled = true;
                emissao.rateOverTime = 4.2f;

                var forma = p.shape;
                forma.enabled = true;
                forma.shapeType = ParticleSystemShapeType.Cone;
                forma.angle = 11f;
                forma.radius = 0.20f;
                forma.rotation = new Vector3(-90f, 0f, 0f);

                var corVida = p.colorOverLifetime;
                corVida.enabled = true;
                var grad = new Gradient();
                grad.SetKeys(
                    new[]
                    {
                        new GradientColorKey(new Color(0.46f, 0.46f, 0.48f), 0f),
                        new GradientColorKey(new Color(0.68f, 0.68f, 0.70f), 1f),
                    },
                    new[]
                    {
                        new GradientAlphaKey(0f, 0f),
                        new GradientAlphaKey(0.65f, 0.16f),
                        new GradientAlphaKey(0.46f, 0.68f),
                        new GradientAlphaKey(0f, 1f),
                    });
                corVida.color = grad;

                var tamanhoVida = p.sizeOverLifetime;
                tamanhoVida.enabled = true;
                tamanhoVida.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.55f, 1f, 1.75f));

                var giroVida = p.rotationOverLifetime;
                giroVida.enabled = true;
                giroVida.z = new ParticleSystem.MinMaxCurve(-0.4f, 0.4f);

                var renderer = p.GetComponent<ParticleSystemRenderer>();
                Material matParticula = AssetDatabase.LoadAssetAtPath<Material>(Raiz + "/Materiais/Particulas/ParticulaSuave.mat")
                    ?? AssetDatabase.LoadAssetAtPath<Material>(PastaRecursos + "Efeitos/RastroTubarao.mat")
                    ?? AssetDatabase.LoadAssetAtPath<Material>(Raiz + "/Materiais/CorDeVertice.mat");
                if (matParticula != null) renderer.sharedMaterial = matParticula;
                renderer.renderMode = ParticleSystemRenderMode.Billboard;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;

                var efeito = raiz.AddComponent<EfeitoPoolPirata>();
                efeito.Configurar(p);
                SalvarPrefab(raiz, PastaPiratas + "FumacaDanoNavio.prefab");
            }
            finally { Object.DestroyImmediate(raiz); }
        }

        private static void MontarPrefabParticula(string nome, Color cor, float tamanho, float velocidade, float vida, short quantidade)
        {
            var raiz = new GameObject(nome);
            try
            {
                var p = raiz.AddComponent<ParticleSystem>();
                p.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                var main = p.main;
                main.duration = 0.25f;
                main.loop = false;
                main.playOnAwake = false;
                main.startLifetime = vida;
                main.startSpeed = velocidade;
                main.startSize = tamanho;
                main.startColor = cor;
                main.maxParticles = quantidade + 4;
                main.gravityModifier = nome == "BolhasNavio" ? -0.35f : -0.15f;
                main.simulationSpace = ParticleSystemSimulationSpace.World;

                var emissao = p.emission;
                emissao.rateOverTime = 0f;
                emissao.SetBursts(new[] { new ParticleSystem.Burst(0f, quantidade) });

                var forma = p.shape;
                forma.shapeType = ParticleSystemShapeType.Sphere;
                forma.radius = 0.28f;

                var renderer = p.GetComponent<ParticleSystemRenderer>();
                Material matParticula = AssetDatabase.LoadAssetAtPath<Material>(PastaRecursos + "Efeitos/RastroTubarao.mat")
                    ?? AssetDatabase.LoadAssetAtPath<Material>(Raiz + "/Materiais/CorDeVertice.mat");
                if (matParticula != null) renderer.sharedMaterial = matParticula;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;

                var efeito = raiz.AddComponent<EfeitoPoolPirata>();
                efeito.Configurar(p);
                SalvarPrefab(raiz, PastaPiratas + nome + ".prefab");
            }
            finally { Object.DestroyImmediate(raiz); }
        }

        // ---------- Prefab principal do Navio Tier 1 ----------

        private static void MontarPrefabNavioTier1(
            Material matCasco, Material matKenney, Material matMadeiraConves, Material matKayKit,
            Material matDestaqueAbordagem, MalhasKenneyNavio malhasKenney)
        {
            var raiz = new GameObject("NavioPirata_T1");
            try
            {
                var corpo = raiz.AddComponent<CorpoFlutuante>();
                corpo.Configurar(2.3f, 6.0f, 0f);
                var soCorpo = new SerializedObject(corpo);
                soCorpo.FindProperty("intensidadeBalanco").floatValue = 0.30f;
                soCorpo.FindProperty("inclinacaoMaxima").floatValue = 4.5f;
                soCorpo.ApplyModifiedPropertiesWithoutUndo();
                var plataforma = raiz.AddComponent<PlataformaNavio>();
                var navio = raiz.AddComponent<NavioPirata>();

                // 1. Casco curvo em tábuas pintadas (MadeiraJangada.mat: madeira natural T1 + faixa molhada escura)
                //    + detalhes/friso dourado/contorno popa/portinholas (NavioKenney.mat) + convés MadeiraJangada.
                if (malhasKenney.CascoMadeiraT1 != null)
                {
                    InstanciarMalhaKenneyAsset(malhasKenney.CascoMadeiraT1, raiz.transform, "CascoMadeira", matMadeiraConves,
                        Vector3.zero, Vector3.zero, Vector3.one, sombra: true);
                    if (malhasKenney.CascoDetalhesT1 != null)
                    {
                        InstanciarMalhaKenneyAsset(malhasKenney.CascoDetalhesT1, raiz.transform, "CascoDetalhes", matKenney,
                            Vector3.zero, Vector3.zero, Vector3.one, sombra: true);
                    }
                }
                else
                {
                    GameObject cascoFallback = InstanciarFbxOuPlaceholder("NavioPequeno_Casco", matCasco, new Vector3(5.0f, 3.0f, 12.5f));
                    cascoFallback.name = "Casco";
                    cascoFallback.transform.SetParent(raiz.transform, false);
                }

                if (malhasKenney.ConvesMadeiraT1 != null)
                {
                    InstanciarMalhaKenneyAsset(malhasKenney.ConvesMadeiraT1, raiz.transform, "ConvesMadeira", matMadeiraConves,
                        Vector3.zero, Vector3.zero, Vector3.one, sombra: false);
                }

                var colisorCascoObj = new GameObject("ColisorCasco");
                colisorCascoObj.transform.SetParent(raiz.transform, false);
                var caixaCasco = colisorCascoObj.AddComponent<BoxCollider>();
                // Abaixo do convés (y <= 1,50) e dentro do costado: bloqueia nadador e tiros baixos sem tampar pontos fracos.
                caixaCasco.center = new Vector3(0f, 0.25f, 0.10f);
                caixaCasco.size = new Vector3(4.80f, 2.50f, 10.60f);

                // 2. PlataformaNavio: convés (topo y = 1,60), proa, tombadilho (topo y = 3,00), 2 rampas nas escadas Kenney,
                //    paredes fechando 100% do contorno sem frestas nas diagonais e 2 pontos de subida nas escadas de corda.
                var platObj = new GameObject("Plataforma");
                platObj.transform.SetParent(raiz.transform, false);
                Transform p = platObj.transform;

                BoxCollider pisoConves = CriarCaixaDesligada(p, "PisoConves", new Vector3(0f, YConvesNavio - 0.10f, -0.35f), new Vector3(4.30f, 0.20f, 4.40f));
                BoxCollider pisoProa = CriarCaixaDesligada(p, "PisoProa", new Vector3(0f, YConvesNavio - 0.10f, 2.85f), new Vector3(2.50f, 0.20f, 2.20f));
                BoxCollider pisoTombTras = CriarCaixaDesligada(p, "PisoTombadilhoTras", new Vector3(0f, YTombadilhoNavio - 0.10f, -4.50f), new Vector3(4.10f, 0.20f, 1.15f));
                BoxCollider pisoTombCentro = CriarCaixaDesligada(p, "PisoTombadilhoCentro", new Vector3(0f, YTombadilhoNavio - 0.10f, -3.28f), new Vector3(2.10f, 0.20f, 1.50f));
                BoxCollider rampaBom = CriarRampaDesligada(p, "RampaTombadilhoBombordo", new Vector3(-1.58f, 2.20f, -2.97f), 32.7f, new Vector3(1.06f, 0.20f, 2.66f));
                BoxCollider rampaEst = CriarRampaDesligada(p, "RampaTombadilhoEstibordo", new Vector3(1.58f, 2.20f, -2.97f), 32.7f, new Vector3(1.06f, 0.20f, 2.66f));

                BoxCollider[] paredes =
                {
                    CriarCaixaDesligada(p, "AmuradaEstibordo", new Vector3(2.30f, 2.35f, -0.35f), new Vector3(0.34f, 1.70f, 4.70f)),
                    CriarCaixaDesligada(p, "AmuradaBombordo", new Vector3(-2.30f, 2.35f, -0.35f), new Vector3(0.34f, 1.70f, 4.70f)),
                    CriarCaixaDesligada(p, "OmbroProaEstibordo", new Vector3(1.78f, 2.20f, 1.82f), new Vector3(1.18f, 1.40f, 0.30f)),
                    CriarCaixaDesligada(p, "OmbroProaBombordo", new Vector3(-1.78f, 2.20f, 1.82f), new Vector3(1.18f, 1.40f, 0.30f)),
                    CriarCaixaDesligada(p, "AmuradaProaEstibordo", new Vector3(1.38f, 2.25f, 2.85f), new Vector3(0.30f, 1.50f, 2.40f)),
                    CriarCaixaDesligada(p, "AmuradaProaBombordo", new Vector3(-1.38f, 2.25f, 2.85f), new Vector3(0.30f, 1.50f, 2.40f)),
                    CriarCaixaDesligada(p, "AmuradaBico", new Vector3(0f, 2.35f, 4.00f), new Vector3(2.90f, 1.60f, 0.30f)),
                    CriarCaixaDesligada(p, "ParedeCabineFrente", new Vector3(0f, 2.30f, -2.55f), new Vector3(2.10f, 1.40f, 0.26f)),
                    CriarCaixaDesligada(p, "ParapeitoTombEstibordo", new Vector3(2.22f, 2.95f, -3.45f), new Vector3(0.34f, 2.80f, 3.40f)),
                    CriarCaixaDesligada(p, "ParapeitoTombBombordo", new Vector3(-2.22f, 2.95f, -3.45f), new Vector3(0.34f, 2.80f, 3.40f)),
                    CriarCaixaDesligada(p, "ParapeitoPopa", new Vector3(0f, 3.55f, -5.12f), new Vector3(4.70f, 1.50f, 0.32f)),
                    CriarCaixaDesligada(p, "BalaustradaTombFrente", new Vector3(0f, 3.45f, -2.55f), new Vector3(2.10f, 0.90f, 0.24f)),
                    CriarCaixaDesligada(p, "BloqueioMastro", new Vector3(0f, 2.20f, 0f), new Vector3(0.52f, 1.20f, 0.52f)),
                    CriarCaixaDesligada(p, "BloqueioTimao", new Vector3(0f, 3.45f, -2.85f), new Vector3(0.50f, 0.90f, 0.45f)),
                };

                // Pontos de subida no topo das escadas: +Z aponta para DENTRO do convés (0,6 m para dentro cai em x = ±2,05).
                Transform subidaEstibordo = CriarPonto(p, "SubidaEstibordo", new Vector3(2.65f, YConvesNavio + 0.05f, 0f), Quaternion.Euler(0f, -90f, 0f));
                Transform subidaBombordo = CriarPonto(p, "SubidaBombordo", new Vector3(-2.65f, YConvesNavio + 0.05f, 0f), Quaternion.Euler(0f, 90f, 0f));

                plataforma.Configurar(
                    new[] { pisoConves, pisoProa, pisoTombTras, pisoTombCentro, rampaBom, rampaEst },
                    paredes,
                    new[] { subidaEstibordo, subidaBombordo });

                // 3. Escadas de corda (encostadas na abertura lateral de embarque em ±2,78, y = 2,48, z = 0)
                var renderersAbordagem = new List<Renderer>(10);
                var marcadoresAbordagem = new List<GameObject>(3);
                MontarEscada(raiz.transform, "EscadaEstibordo", matCasco, matDestaqueAbordagem, new Vector3(2.78f, 2.48f, 0f), 90f, renderersAbordagem, marcadoresAbordagem);
                MontarEscada(raiz.transform, "EscadaBombordo", matCasco, matDestaqueAbordagem, new Vector3(-2.78f, 2.48f, 0f), -90f, renderersAbordagem, marcadoresAbordagem);

                // 4. Pontos fracos na ordem canônica: [0] Canhão Bombordo, [1] Canhão Estibordo, [2] Mastro, [3] Leme.
                PontoFracoNavio pfCanhaoBombordo = MontarCanhao(raiz.transform, "Canhao_Bombordo", 0, -1, matKenney, malhasKenney.InverterZCanhao, new Vector3(-1.66f, YConvesNavio, 1.16f), -90f, out CanhaoPirata canhaoBombordo);
                PontoFracoNavio pfCanhaoEstibordo = MontarCanhao(raiz.transform, "Canhao_Estibordo", 1, 1, matKenney, malhasKenney.InverterZCanhao, new Vector3(1.66f, YConvesNavio, 1.16f), 90f, out CanhaoPirata canhaoEstibordo);
                PontoFracoNavio pfMastro = MontarMastro(raiz.transform, 2, matCasco, matKenney, malhasKenney, out GameObject bandeiraPirata, out GameObject bandeiraBranca, out Transform velaInteira, out Transform velaRasgada);
                PontoFracoNavio pfLeme = MontarLeme(raiz.transform, 3, matCasco);

                // 5. Prancha de abordagem (desligada até ficar Abordável)
                PranchaAbordagem prancha = MontarPrancha(raiz.transform, matKenney, matDestaqueAbordagem, renderersAbordagem, marcadoresAbordagem);

                // 6. Saque no convés (baú principal no tombadilho + barril e caixote no convés — IDs preservados)
                ContainerSaqueNavio bau = MontarBau(raiz.transform, matKenney, malhasKenney);
                bau.transform.localPosition = new Vector3(0f, YTombadilhoNavio, -4.30f);
                ContainerSaqueNavio barril = MontarPropSaque(raiz.transform, "BarrilNavio", "barril", matKenney, new Vector3(-1.50f, YConvesNavio, -1.25f), 0f, new Vector3(0.72f, 0.84f, 0.72f), "barrel");
                ContainerSaqueNavio caixote = MontarPropSaque(raiz.transform, "CaixoteNavio", "caixote", matKenney, new Vector3(1.50f, YConvesNavio, -1.25f), 16f, new Vector3(0.80f, 0.78f, 0.80f), "crate");

                // 7. Acabamentos decorativos Kenney + A7 KayKit (HalloweenBits + MedievalHexagon) + tochas de parede.
                var excluirSubarvores = new List<Transform>(8)
                {
                    prancha.transform,
                    bandeiraPirata.transform,
                    bandeiraBranca.transform,
                    velaInteira,
                    velaRasgada,
                };
                MontarDecoracaoTier1(raiz.transform, matKenney, matKayKit, malhasKenney, excluirSubarvores);

                // M5-01: combina casco e peças decorativas fixas por material (mantendo pontos fracos, canhões,
                // prancha, escadas de abordagem, containers, velas, bandeiras de rendição e tochas separados).
                CombinadorIlha.CombinarNavio(
                    raiz,
                    PastaModelosCombinados,
                    "NavioT1",
                    excluirSubarvores: excluirSubarvores,
                    excluirRenderers: renderersAbordagem);

                navio.ConfigurarPrefab(
                    corpo,
                    plataforma,
                    new[] { pfCanhaoBombordo, pfCanhaoEstibordo, pfMastro, pfLeme },
                    new[] { canhaoBombordo, canhaoEstibordo },
                    new[] { bau, barril, caixote },
                    prancha,
                    bandeiraPirata,
                    bandeiraBranca,
                    velaInteira,
                    velaRasgada);
                navio.ConfigurarDestaquesAbordagem(renderersAbordagem.ToArray(), marcadoresAbordagem.ToArray());

                SalvarPrefab(raiz, PastaPiratas + "NavioPirata_T1.prefab");
            }
            finally { Object.DestroyImmediate(raiz); }
        }

        private static void MontarEscada(
            Transform pai, string nome, Material mat, Material matDestaque, Vector3 pos, float rotY,
            List<Renderer> renderersAbordagem, List<GameObject> marcadoresAbordagem)
        {
            GameObject escada = InstanciarFbxOuPlaceholder("EscadaCorda", mat, new Vector3(0.75f, 2.50f, 0.12f), sombra: false);
            escada.name = nome;
            escada.transform.SetParent(pai, false);
            escada.transform.localPosition = pos;
            escada.transform.localRotation = Quaternion.Euler(0f, rotY, 0f);

            if (renderersAbordagem != null)
                renderersAbordagem.AddRange(escada.GetComponentsInChildren<Renderer>(true));

            if (matDestaque != null)
            {
                Mesh malhaDestaque = ObterMalhaDestaqueEscada();
                MeshRenderer marcador = CriarCamadaMalha(escada.transform, "DestaqueEscada", malhaDestaque, matDestaque, Vector3.zero);
                marcador.gameObject.SetActive(false);
                marcadoresAbordagem?.Add(marcador.gameObject);
            }
        }

        private static PontoFracoNavio MontarCanhao(
            Transform pai, string nome, int indice, int lado, Material matKenney, bool inverterZCanhao, Vector3 pos, float rotY,
            out CanhaoPirata canhao)
        {
            var obj = new GameObject(nome);
            obj.transform.SetParent(pai, false);
            obj.transform.localPosition = pos;
            obj.transform.localRotation = Quaternion.Euler(0f, rotY, 0f);

            // Canhão naval Kenney sobre rodas (boca sempre orientada para +Z / fora da portinhola).
            GameObject inteiro = InstanciarKenneyNormalizadoUniforme(
                "cannon-mobile", obj.transform, "Inteiro", matKenney,
                alvo: 0.86f, usarAlturaY: true,
                new Vector3(0f, 0f, 0.18f),
                inverterZCanhao ? new Vector3(0f, 180f, 0f) : Vector3.zero,
                sombra: true);
            if (inteiro == null)
            {
                inteiro = InstanciarFbxOuPlaceholder("CanhaoNavio", matKenney, new Vector3(0.85f, 0.90f, 1.50f));
                inteiro.name = "Inteiro";
                inteiro.transform.SetParent(obj.transform, false);
            }

            // Estado quebrado: cano Kenney tombado sobre estilhaços de pranchas (0 colisores).
            var quebrado = new GameObject("Quebrado");
            quebrado.transform.SetParent(obj.transform, false);
            GameObject canoTombado = InstanciarKenneyNormalizadoUniforme(
                "cannon", quebrado.transform, "CanoTombado", matKenney,
                alvo: 0.60f, usarAlturaY: true,
                new Vector3(-0.08f, 0.02f, 0.12f),
                new Vector3(18f, inverterZCanhao ? 154f : -26f, 52f),
                sombra: true);
            if (canoTombado != null)
            {
                InstanciarKenneyNormalizadoBox("platform-planks", quebrado.transform, "Estilhaco_A", matKenney,
                    new Vector3(0.75f, 0.09f, 0.42f), new Vector3(0.24f, 0f, -0.14f), new Vector3(0f, 24f, 6f), sombra: false);
                InstanciarKenneyNormalizadoBox("platform-planks", quebrado.transform, "Estilhaco_B", matKenney,
                    new Vector3(0.58f, 0.08f, 0.34f), new Vector3(-0.22f, 0f, 0.32f), new Vector3(0f, -38f, -5f), sombra: false);
            }
            else
            {
                GameObject fallbackQuebrado = InstanciarFbxOuPlaceholder("CanhaoNavioQuebrado", matKenney, new Vector3(0.90f, 0.55f, 1.35f));
                fallbackQuebrado.transform.SetParent(quebrado.transform, false);
            }
            quebrado.SetActive(false);

            Transform boca = CriarPonto(obj.transform, "Boca", new Vector3(0f, 0.56f, 0.96f), Quaternion.identity);

            var col = obj.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, 0.55f, 0.25f);
            col.size = new Vector3(1.10f, 1.05f, 1.75f);

            var vida = obj.AddComponent<Vida>();
            ConfigurarAlvoCombate(obj, vida, new Vector3(0f, 0.56f, 0.30f), 0.95f);

            var pf = obj.AddComponent<PontoFracoNavio>();
            pf.ConfigurarPrefab(TipoPontoFraco.Canhao, indice, inteiro, quebrado, new Collider[] { col });

            canhao = obj.AddComponent<CanhaoPirata>();
            canhao.ConfigurarPrefab(pf, boca, lado);
            return pf;
        }

        private static PontoFracoNavio MontarMastro(
            Transform pai, int indice, Material matCasco, Material matKenney, MalhasKenneyNavio malhasKenney,
            out GameObject bandeiraPirata, out GameObject bandeiraBranca,
            out Transform velaInteira, out Transform velaRasgada)
        {
            var obj = new GameObject("Mastro");
            obj.transform.SetParent(pai, false);
            obj.transform.localPosition = new Vector3(0f, 1.60f, 0f);

            // Mastro Kenney único com cesto da gávea (altura 9,04 m) + enxárcias até o corrimão da amurada.
            GameObject poste = InstanciarKenney(
                "mast", obj.transform, "Poste", matKenney,
                Vector3.zero, Vector3.zero, new Vector3(0.88f, 1.15f, 0.88f), sombra: true);
            if (poste == null)
            {
                poste = InstanciarFbxOuPlaceholder("NavioPequeno_Mastro", matCasco, new Vector3(0.45f, 8.60f, 0.45f));
                poste.name = "Poste";
                poste.transform.SetParent(obj.transform, false);
            }
            if (malhasKenney.EnxarciaT1 != null)
            {
                InstanciarMalhaKenneyAsset(malhasKenney.EnxarciaT1, obj.transform, "Enxarcia", matKenney,
                    Vector3.zero, Vector3.zero, Vector3.one, sombra: false);
            }

            // Tier 1: vela clara com 3 remendos 3D sólidos (sem transparência) e versão rasgada em farrapos sólidos.
            GameObject vInteira = malhasKenney.VelaT1ClaraRemendada != null
                ? InstanciarMalhaKenneyAsset(malhasKenney.VelaT1ClaraRemendada, obj.transform, "VelaInteira", matKenney,
                    new Vector3(0f, 6.00f, 0.28f), Vector3.zero, Vector3.one, sombra: true)
                : InstanciarFbxOuPlaceholder("NavioPequeno_Vela", matCasco, new Vector3(4.60f, 4.20f, 0.40f));
            if (vInteira.transform.parent != obj.transform)
            {
                vInteira.name = "VelaInteira";
                vInteira.transform.SetParent(obj.transform, false);
                vInteira.transform.localPosition = new Vector3(0f, 6.00f, 0.28f);
            }
            velaInteira = vInteira.transform;

            GameObject vRasgada = malhasKenney.VelaT1Rasgada != null
                ? InstanciarMalhaKenneyAsset(malhasKenney.VelaT1Rasgada, obj.transform, "VelaRasgada", matKenney,
                    new Vector3(0f, 6.00f, 0.28f), Vector3.zero, Vector3.one, sombra: true)
                : InstanciarFbxOuPlaceholder("NavioPequeno_VelaRasgada", matCasco, new Vector3(4.20f, 2.20f, 0.40f));
            if (vRasgada.transform.parent != obj.transform)
            {
                vRasgada.name = "VelaRasgada";
                vRasgada.transform.SetParent(obj.transform, false);
                vRasgada.transform.localPosition = new Vector3(0f, 6.00f, 0.28f);
            }
            vRasgada.SetActive(false);
            velaRasgada = vRasgada.transform;

            bandeiraPirata = InstanciarFbxOuPlaceholder("BandeiraPirata", matCasco, new Vector3(0.08f, 0.90f, 1.50f), sombra: false);
            bandeiraPirata.name = "BandeiraPirata";
            bandeiraPirata.transform.SetParent(obj.transform, false);
            bandeiraPirata.transform.localPosition = new Vector3(0f, 8.40f, -0.09f);

            bandeiraBranca = InstanciarFbxOuPlaceholder("BandeiraBranca", matCasco, new Vector3(0.08f, 0.90f, 1.50f), sombra: false);
            bandeiraBranca.name = "BandeiraBranca";
            bandeiraBranca.transform.SetParent(obj.transform, false);
            bandeiraBranca.transform.localPosition = new Vector3(0f, 8.40f, -0.09f);
            bandeiraBranca.SetActive(false);

            var col = obj.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, 4.40f, 0.15f);
            col.size = new Vector3(2.60f, 5.40f, 1.20f);

            var vida = obj.AddComponent<Vida>();
            ConfigurarAlvoCombate(obj, vida, new Vector3(0f, 4.40f, 0.15f), 1.6f);

            var pf = obj.AddComponent<PontoFracoNavio>();
            pf.ConfigurarPrefab(
                TipoPontoFraco.Mastro,
                indice,
                inteiro: null,
                quebrado: null,
                colisores: new Collider[] { col },
                desligarExtras: new[] { vInteira },
                ligarExtras: new[] { vRasgada });
            return pf;
        }

        private static PontoFracoNavio MontarLeme(Transform pai, int indice, Material mat)
        {
            var obj = new GameObject("Leme");
            obj.transform.SetParent(pai, false);
            obj.transform.localPosition = new Vector3(0f, 0f, -4.85f);

            GameObject inteiro = InstanciarFbxOuPlaceholder("NavioPequeno_Leme", mat, new Vector3(0.35f, 2.20f, 1.00f));
            inteiro.name = "Inteiro";
            inteiro.transform.SetParent(obj.transform, false);

            GameObject quebrado = InstanciarFbxOuPlaceholder("NavioPequeno_LemeQuebrado", mat, new Vector3(0.35f, 1.30f, 0.80f));
            quebrado.name = "Quebrado";
            quebrado.transform.SetParent(obj.transform, false);
            quebrado.SetActive(false);

            var col = obj.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, 0.75f, -0.25f);
            col.size = new Vector3(1.00f, 2.20f, 1.25f);

            var vida = obj.AddComponent<Vida>();
            ConfigurarAlvoCombate(obj, vida, new Vector3(0f, 0.75f, -0.25f), 1.1f);

            var pf = obj.AddComponent<PontoFracoNavio>();
            pf.ConfigurarPrefab(TipoPontoFraco.Leme, indice, inteiro, quebrado, new Collider[] { col });
            return pf;
        }

        private static PranchaAbordagem MontarPrancha(
            Transform pai, Material matKenney, Material matDestaque,
            List<Renderer> renderersAbordagem, List<GameObject> marcadoresAbordagem)
        {
            var obj = new GameObject("PranchaAbordagem");
            obj.transform.SetParent(pai, false);
            obj.transform.localPosition = new Vector3(4.5f, 2.0f, 0f);

            // 3 módulos Kenney platform-planks enfileirados formando passarela de 6 m (topo y = 0,12, abaixo do DestaquePrancha em y = 0,135).
            var visual = new GameObject("Visual");
            visual.transform.SetParent(obj.transform, false);
            GameObject p0 = InstanciarKenneyNormalizadoBox("platform-planks", visual.transform, "Tabuas_0", matKenney,
                new Vector3(0.86f, 0.12f, 2.04f), new Vector3(0f, 0f, -2.00f), Vector3.zero, sombra: true);
            if (p0 != null)
            {
                InstanciarKenneyNormalizadoBox("platform-planks", visual.transform, "Tabuas_1", matKenney,
                    new Vector3(0.86f, 0.12f, 2.04f), new Vector3(0f, 0f, 0f), new Vector3(0f, 180f, 0f), sombra: true);
                InstanciarKenneyNormalizadoBox("platform-planks", visual.transform, "Tabuas_2", matKenney,
                    new Vector3(0.86f, 0.12f, 2.04f), new Vector3(0f, 0f, 2.00f), Vector3.zero, sombra: true);
            }
            else
            {
                GameObject fallback = InstanciarFbxOuPlaceholder("Prancha", matKenney, new Vector3(0.85f, 0.12f, 6.0f));
                fallback.transform.SetParent(visual.transform, false);
            }

            if (renderersAbordagem != null)
                renderersAbordagem.AddRange(visual.GetComponentsInChildren<Renderer>(true));

            if (matDestaque != null)
            {
                Mesh malhaDestaque = ObterMalhaDestaquePrancha();
                MeshRenderer marcador = CriarCamadaMalha(obj.transform, "DestaquePrancha", malhaDestaque, matDestaque, Vector3.zero);
                marcador.gameObject.SetActive(false);
                marcadoresAbordagem?.Add(marcador.gameObject);
            }

            Transform pontaConves = CriarPonto(obj.transform, "PontaConves", new Vector3(0f, 0.30f, -2.20f), Quaternion.identity);
            Transform pontaJangada = CriarPonto(obj.transform, "PontaJangada", new Vector3(0f, 0.30f, 2.20f), Quaternion.identity);

            var prancha = obj.AddComponent<PranchaAbordagem>();
            prancha.ConfigurarPrefab(pontaConves, pontaJangada);
            obj.SetActive(false);
            return prancha;
        }

        private static ContainerSaqueNavio MontarBau(
            Transform pai, Material matKenney, MalhasKenneyNavio malhasKenney, float escalaVisual = 1f)
        {
            var obj = new GameObject("BauNavio");
            obj.transform.SetParent(pai, false);
            obj.transform.localPosition = new Vector3(0f, 1.60f, -4.65f);

            Transform pivTampa = new GameObject("Tampa").transform;
            pivTampa.SetParent(obj.transform, false);

            if (malhasKenney.BauBase != null && malhasKenney.BauTampa != null)
            {
                InstanciarMalhaKenneyAsset(malhasKenney.BauBase, obj.transform, "Base", matKenney,
                    Vector3.zero, Vector3.zero, Vector3.one * escalaVisual, sombra: true);
                pivTampa.localPosition = malhasKenney.DobradicaBau * escalaVisual;
                InstanciarMalhaKenneyAsset(malhasKenney.BauTampa, pivTampa, "MalhaTampa", matKenney,
                    Vector3.zero, Vector3.zero, Vector3.one * escalaVisual, sombra: true);
            }
            else
            {
                GameObject baseBau = InstanciarFbxOuPlaceholder("BauNavio_Base", matKenney, new Vector3(0.95f, 0.45f, 0.62f));
                baseBau.name = "Base";
                baseBau.transform.SetParent(obj.transform, false);

                pivTampa.localPosition = new Vector3(0f, 0.44f, -0.30f);

                GameObject malhaTampa = InstanciarFbxOuPlaceholder("BauNavio_Tampa", matKenney, new Vector3(0.95f, 0.25f, 0.62f));
                malhaTampa.name = "MalhaTampa";
                malhaTampa.transform.SetParent(pivTampa, false);
            }

            var col = obj.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, 0.35f, 0f);
            col.size = new Vector3(0.98f, 0.70f, 0.66f);

            var saque = obj.AddComponent<ContainerSaqueNavio>();
            saque.ConfigurarPrefab("bau", principal: true, tampaBau: pivTampa);
            return saque;
        }

        private static ContainerSaqueNavio MontarPropSaque(
            Transform pai, string nomeFbx, string idContainer, Material mat, Vector3 pos, float rotY, Vector3 tamanhoCaixa,
            string nomeKenneyFbx = null)
        {
            var obj = new GameObject(nomeFbx);
            obj.transform.SetParent(pai, false);
            obj.transform.localPosition = pos;
            obj.transform.localRotation = Quaternion.Euler(0f, rotY, 0f);

            GameObject visual = !string.IsNullOrEmpty(nomeKenneyFbx)
                ? InstanciarKenneyNormalizadoUniforme(nomeKenneyFbx, obj.transform, "Visual", mat,
                    alvo: tamanhoCaixa.y, usarAlturaY: true, Vector3.zero, Vector3.zero, sombra: true)
                : null;
            if (visual == null)
            {
                visual = InstanciarFbxOuPlaceholder(nomeFbx, mat, tamanhoCaixa);
                visual.name = "Visual";
                visual.transform.SetParent(obj.transform, false);
            }

            var col = obj.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, tamanhoCaixa.y * 0.5f, 0f);
            col.size = tamanhoCaixa;

            var saque = obj.AddComponent<ContainerSaqueNavio>();
            saque.ConfigurarPrefab(idContainer, principal: false);
            return saque;
        }

        // ---------- Auxiliares de editor ----------

        private static void ConfigurarAlvoCombate(GameObject obj, Vida vida, Vector3 centroLocal, float raio)
        {
            var alvo = obj.AddComponent<AlvoCombate>();
            var so = new SerializedObject(alvo);
            so.FindProperty("receptor").objectReferenceValue = vida;
            so.FindProperty("centroLocal").vector3Value = centroLocal;
            so.FindProperty("raioSemColisor").floatValue = raio;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static BoxCollider CriarCaixaDesligada(Transform pai, string nome, Vector3 centro, Vector3 tamanho)
        {
            var obj = new GameObject(nome);
            obj.transform.SetParent(pai, false);
            var caixa = obj.AddComponent<BoxCollider>();
            caixa.center = centro;
            caixa.size = tamanho;
            caixa.enabled = false; // PlataformaNavio lê só a geometria (sem física)
            return caixa;
        }

        private static BoxCollider CriarRampaDesligada(Transform pai, string nome, Vector3 posLocal, float inclinacaoXGraus, Vector3 tamanho)
        {
            var obj = new GameObject(nome);
            obj.transform.SetParent(pai, false);
            obj.transform.localPosition = posLocal;
            obj.transform.localRotation = Quaternion.Euler(inclinacaoXGraus, 0f, 0f); // +X inclina a frente (+Z) para baixo
            var caixa = obj.AddComponent<BoxCollider>();
            caixa.center = Vector3.zero;
            caixa.size = tamanho;
            caixa.enabled = false; // PlataformaNavio lê só a geometria (sem física)
            return caixa;
        }

        private static Transform CriarPonto(Transform pai, string nome, Vector3 pos, Quaternion rot)
        {
            var t = new GameObject(nome).transform;
            t.SetParent(pai, false);
            t.localPosition = pos;
            t.localRotation = rot;
            return t;
        }

        private static void ConfigurarImportadoresFbx()
        {
            string[][] listas = { ModelosFbx, ModelosFbxTier2 };
            foreach (string[] lista in listas)
            for (int i = 0; i < lista.Length; i++)
            {
                string caminho = PastaModelos + lista[i] + ".fbx";
                var imp = AssetImporter.GetAtPath(caminho) as ModelImporter;
                if (imp == null) continue;

                bool mudou = imp.materialImportMode != ModelImporterMaterialImportMode.None
                    || imp.importAnimation
                    || imp.importCameras
                    || imp.importLights
                    || imp.addCollider
                    || imp.isReadable
                    || imp.meshCompression != ModelImporterMeshCompression.Medium;
                if (!mudou) continue;

                imp.globalScale = 1f;
                imp.useFileScale = true;
                imp.materialImportMode = ModelImporterMaterialImportMode.None;
                imp.importAnimation = false;
                imp.animationType = ModelImporterAnimationType.None;
                imp.importCameras = false;
                imp.importLights = false;
                imp.addCollider = false;
                imp.isReadable = false;
                imp.meshCompression = ModelImporterMeshCompression.Medium;
                imp.SaveAndReimport();
            }
        }

        private static GameObject InstanciarFbxOuPlaceholder(
            string nomeFbx, Material mat, Vector3 tamanhoPlaceholder, bool sombra = true, bool esfera = false)
        {
            string caminho = PastaModelos + nomeFbx + ".fbx";
            GameObject fbx = AssetDatabase.LoadAssetAtPath<GameObject>(caminho);
            GameObject instancia;

            if (fbx != null)
            {
                instancia = (GameObject)Object.Instantiate(fbx);
                instancia.name = nomeFbx;
            }
            else
            {
                Debug.LogWarning($"{Marca} FBX não encontrado ({caminho}): usando placeholder simples.");
                instancia = GameObject.CreatePrimitive(esfera ? PrimitiveType.Sphere : PrimitiveType.Cube);
                instancia.name = nomeFbx + "_PH";
                instancia.transform.localScale = tamanhoPlaceholder;
            }

            foreach (Collider c in instancia.GetComponentsInChildren<Collider>(true))
                Object.DestroyImmediate(c);

            foreach (Renderer r in instancia.GetComponentsInChildren<Renderer>(true))
            {
                if (mat != null)
                {
                    var mats = new Material[Math.Max(1, r.sharedMaterials.Length)];
                    for (int i = 0; i < mats.Length; i++) mats[i] = mat;
                    r.sharedMaterials = mats;
                }
                r.shadowCastingMode = sombra ? ShadowCastingMode.On : ShadowCastingMode.Off;
                r.receiveShadows = true;
            }
            return instancia;
        }

        private static Material ObterMaterialAnelImpacto()
        {
            string caminho = PastaMateriais + "AnelImpacto.mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(caminho);
            Shader emissivo = Shader.Find("Jogo/Emissivo") ?? AssetDatabase.LoadAssetAtPath<Shader>(Raiz + "/Shaders/Emissivo.shader");
            if (mat == null)
            {
                Shader s = emissivo ?? Shader.Find("Jogo/Toon");
                mat = new Material(s) { name = "AnelImpacto" };
                AssetDatabase.CreateAsset(mat, caminho);
            }
            if (emissivo != null && mat.shader != emissivo) mat.shader = emissivo;
            Color ambar = new Color(1.00f, 0.60f, 0.14f, 1f);
            mat.SetColor("_CorBase", ambar);
            mat.SetColor("_CorBrilho", new Color(1.00f, 0.90f, 0.50f, 1f));
            mat.SetFloat("_Intensidade", 1.85f);
            mat.SetFloat("_RuidoForca", 0.10f);
            mat.SetFloat("_PulsoVelocidade", 0f);
            mat.SetFloat("_PulsoAmplitude", 0f);
            mat.SetFloat("_BordaForca", 0.15f);
            mat.SetFloat("_Cull", (float)CullMode.Off);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Material ObterMaterialAnelBorda()
        {
            string caminho = PastaMateriais + "AnelImpactoBorda.mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(caminho);
            Shader emissivo = Shader.Find("Jogo/Emissivo") ?? AssetDatabase.LoadAssetAtPath<Shader>(Raiz + "/Shaders/Emissivo.shader");
            if (mat == null)
            {
                mat = new Material(emissivo ?? Shader.Find("Jogo/Toon")) { name = "AnelImpactoBorda" };
                AssetDatabase.CreateAsset(mat, caminho);
            }
            if (emissivo != null && mat.shader != emissivo) mat.shader = emissivo;
            mat.SetColor("_CorBase", new Color(0.11f, 0.025f, 0.025f, 1f));
            mat.SetColor("_CorBrilho", new Color(0.20f, 0.045f, 0.04f, 1f));
            mat.SetFloat("_Intensidade", 0.85f);
            mat.SetFloat("_RuidoForca", 0f);
            mat.SetFloat("_PulsoVelocidade", 0f);
            mat.SetFloat("_PulsoAmplitude", 0f);
            mat.SetFloat("_BordaForca", 0f);
            mat.SetFloat("_Cull", (float)CullMode.Off);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Material ObterMaterialAnelPreenchimento()
        {
            string caminho = PastaMateriais + "AnelImpactoPreenchimento.mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(caminho);
            Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit")
                ?? Shader.Find("Universal Render Pipeline/Unlit");
            if (mat == null)
            {
                mat = new Material(shader) { name = "AnelImpactoPreenchimento" };
                AssetDatabase.CreateAsset(mat, caminho);
            }
            else if (shader != null && mat.shader != shader)
            {
                mat.shader = shader;
            }
            mat.SetFloat("_Surface", 1f);
            mat.SetFloat("_Blend", 0f);
            mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            mat.SetFloat("_ZWrite", 0f);
            mat.SetFloat("_Cull", (float)CullMode.Off);
            mat.SetOverrideTag("RenderType", "Transparent");
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.renderQueue = (int)RenderQueue.Transparent;
            mat.SetColor("_BaseColor", new Color(1.00f, 0.62f, 0.14f, 0.48f));
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Material ObterMaterialDestaqueAbordagem()
        {
            string caminho = PastaMateriais + "DestaqueAbordagem.mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(caminho);
            Shader emissivo = Shader.Find("Jogo/Emissivo") ?? AssetDatabase.LoadAssetAtPath<Shader>(Raiz + "/Shaders/Emissivo.shader");
            if (mat == null)
            {
                mat = new Material(emissivo ?? Shader.Find("Jogo/Toon")) { name = "DestaqueAbordagem" };
                AssetDatabase.CreateAsset(mat, caminho);
            }
            if (emissivo != null && mat.shader != emissivo) mat.shader = emissivo;
            mat.SetColor("_CorBase", TemaUI.Latao);
            mat.SetColor("_CorBrilho", new Color(1.00f, 0.95f, 0.74f, 1f));
            mat.SetFloat("_Intensidade", 1.35f);
            mat.SetFloat("_RuidoForca", 0.12f);
            mat.SetFloat("_PulsoVelocidade", 2.6f);
            mat.SetFloat("_PulsoAmplitude", 0.20f);
            mat.SetFloat("_BordaForca", 0.25f);
            mat.SetFloat("_Cull", (float)CullMode.Off);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        // ---------- Malhas leves de efeito salvas em asset (nunca criadas em tempo de execução) ----------

        private static MeshRenderer CriarCamadaMalha(Transform pai, string nome, Mesh malha, Material mat, Vector3 posLocal)
        {
            var obj = new GameObject(nome);
            obj.transform.SetParent(pai, false);
            obj.transform.localPosition = posLocal;
            obj.AddComponent<MeshFilter>().sharedMesh = malha;
            var r = obj.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            return r;
        }

        private static Mesh SalvarOuAtualizarMalhaAsset(string caminho, string nome, Action<Mesh> preencher)
        {
            Mesh malha = AssetDatabase.LoadAssetAtPath<Mesh>(caminho);
            if (malha == null)
            {
                malha = new Mesh { name = nome };
                preencher(malha);
                AssetDatabase.CreateAsset(malha, caminho);
            }
            else
            {
                malha.Clear();
                malha.name = nome;
                preencher(malha);
                EditorUtility.SetDirty(malha);
            }
            return malha;
        }

        private static Mesh ObterMalhaAnelPlano(string caminho, string nome, float raioInterno, float raioExterno, int segmentos)
        {
            return SalvarOuAtualizarMalhaAsset(caminho, nome, m =>
            {
                int n = Mathf.Max(8, segmentos);
                var verts = new Vector3[n * 2];
                var normais = new Vector3[n * 2];
                var uvs = new Vector2[n * 2];
                var cores = new Color32[n * 2];
                var tris = new int[n * 6];
                var branco = new Color32(255, 255, 255, 255);

                for (int i = 0; i < n; i++)
                {
                    float ang = (Mathf.PI * 2f * i) / n;
                    float s = Mathf.Sin(ang);
                    float c = Mathf.Cos(ang);
                    int idx = i * 2;
                    verts[idx] = new Vector3(s * raioInterno, 0f, c * raioInterno);
                    verts[idx + 1] = new Vector3(s * raioExterno, 0f, c * raioExterno);
                    normais[idx] = Vector3.up;
                    normais[idx + 1] = Vector3.up;
                    float u = (float)i / n;
                    uvs[idx] = new Vector2(u, 0f);
                    uvs[idx + 1] = new Vector2(u, 1f);
                    cores[idx] = branco;
                    cores[idx + 1] = branco;

                    int prox = ((i + 1) % n) * 2;
                    int t = i * 6;
                    tris[t] = idx;
                    tris[t + 1] = idx + 1;
                    tris[t + 2] = prox + 1;
                    tris[t + 3] = idx;
                    tris[t + 4] = prox + 1;
                    tris[t + 5] = prox;
                }

                m.vertices = verts;
                m.normals = normais;
                m.uv = uvs;
                m.colors32 = cores;
                m.triangles = tris;
                m.RecalculateBounds();
            });
        }

        private static Mesh ObterMalhaDiscoPlano(string caminho, string nome, float raio, int segmentos)
        {
            return SalvarOuAtualizarMalhaAsset(caminho, nome, m =>
            {
                int n = Mathf.Max(8, segmentos);
                var verts = new Vector3[n + 1];
                var normais = new Vector3[n + 1];
                var uvs = new Vector2[n + 1];
                var cores = new Color32[n + 1];
                var tris = new int[n * 3];

                verts[0] = Vector3.zero;
                normais[0] = Vector3.up;
                uvs[0] = new Vector2(0.5f, 0.5f);
                // Centro levemente mais translúcido que a borda para manter o piso legível e destacar o avanço.
                cores[0] = new Color32(255, 255, 255, 148);

                var borda = new Color32(255, 255, 255, 255);
                for (int i = 0; i < n; i++)
                {
                    float ang = (Mathf.PI * 2f * i) / n;
                    float s = Mathf.Sin(ang);
                    float c = Mathf.Cos(ang);
                    verts[i + 1] = new Vector3(s * raio, 0f, c * raio);
                    normais[i + 1] = Vector3.up;
                    uvs[i + 1] = new Vector2(0.5f + s * 0.5f, 0.5f + c * 0.5f);
                    cores[i + 1] = borda;

                    int prox = (i + 1) % n;
                    int t = i * 3;
                    tris[t] = 0;
                    tris[t + 1] = i + 1;
                    tris[t + 2] = prox + 1;
                }

                m.vertices = verts;
                m.normals = normais;
                m.uv = uvs;
                m.colors32 = cores;
                m.triangles = tris;
                m.RecalculateBounds();
            });
        }

        private static Mesh ObterMalhaDestaquePrancha()
        {
            return SalvarOuAtualizarMalhaAsset(PastaMateriais + "MalhaDestaquePrancha.asset", "MalhaDestaquePrancha", m =>
            {
                var verts = new List<Vector3>(16);
                var normais = new List<Vector3>(16);
                var uvs = new List<Vector2>(16);
                var cores = new List<Color32>(16);
                var tris = new List<int>(24);

                // Duas guias laterais finas em latão quente acompanhando as bordas da prancha (6 m em Z).
                AdicionarFaixaHorizontal(verts, normais, uvs, cores, tris, new Vector3(-0.415f, 0.135f, 0f), 0.055f, 5.40f);
                AdicionarFaixaHorizontal(verts, normais, uvs, cores, tris, new Vector3(0.415f, 0.135f, 0f), 0.055f, 5.40f);
                // Dois frisos discretos nas pontas (embarque/desembarque).
                AdicionarFaixaHorizontal(verts, normais, uvs, cores, tris, new Vector3(0f, 0.138f, 2.55f), 0.78f, 0.07f);
                AdicionarFaixaHorizontal(verts, normais, uvs, cores, tris, new Vector3(0f, 0.138f, -2.55f), 0.78f, 0.07f);

                m.SetVertices(verts);
                m.SetNormals(normais);
                m.SetUVs(0, uvs);
                m.SetColors(cores);
                m.SetTriangles(tris, 0);
                m.RecalculateBounds();
            });
        }

        private static Mesh ObterMalhaDestaqueEscada()
        {
            return SalvarOuAtualizarMalhaAsset(PastaMateriais + "MalhaDestaqueEscada.asset", "MalhaDestaqueEscada", m =>
            {
                var verts = new List<Vector3>(16);
                var normais = new List<Vector3>(16);
                var uvs = new List<Vector2>(16);
                var cores = new List<Color32>(16);
                var tris = new List<int>(24);

                // Guias finas nos cordões superiores e no degrau de topo (EscadaCorda: pivô topo, desce -Y, frente +Z).
                AdicionarFaixaVerticalZ(verts, normais, uvs, cores, tris, new Vector3(-0.35f, -0.82f, 0.09f), 0.045f, 1.50f);
                AdicionarFaixaVerticalZ(verts, normais, uvs, cores, tris, new Vector3(0.35f, -0.82f, 0.09f), 0.045f, 1.50f);
                AdicionarFaixaVerticalZ(verts, normais, uvs, cores, tris, new Vector3(0f, -0.07f, 0.10f), 0.74f, 0.065f);

                m.SetVertices(verts);
                m.SetNormals(normais);
                m.SetUVs(0, uvs);
                m.SetColors(cores);
                m.SetTriangles(tris, 0);
                m.RecalculateBounds();
            });
        }

        private static void AdicionarFaixaHorizontal(
            List<Vector3> verts, List<Vector3> normais, List<Vector2> uvs, List<Color32> cores, List<int> tris,
            Vector3 centro, float larguraX, float comprimentoZ)
        {
            int b = verts.Count;
            float hx = larguraX * 0.5f;
            float hz = comprimentoZ * 0.5f;
            var branco = new Color32(255, 255, 255, 255);

            verts.Add(new Vector3(centro.x - hx, centro.y, centro.z - hz));
            verts.Add(new Vector3(centro.x - hx, centro.y, centro.z + hz));
            verts.Add(new Vector3(centro.x + hx, centro.y, centro.z + hz));
            verts.Add(new Vector3(centro.x + hx, centro.y, centro.z - hz));
            for (int i = 0; i < 4; i++) { normais.Add(Vector3.up); cores.Add(branco); }
            uvs.Add(new Vector2(0f, 0f)); uvs.Add(new Vector2(0f, 1f));
            uvs.Add(new Vector2(1f, 1f)); uvs.Add(new Vector2(1f, 0f));
            tris.Add(b); tris.Add(b + 1); tris.Add(b + 2);
            tris.Add(b); tris.Add(b + 2); tris.Add(b + 3);
        }

        private static void AdicionarFaixaVerticalZ(
            List<Vector3> verts, List<Vector3> normais, List<Vector2> uvs, List<Color32> cores, List<int> tris,
            Vector3 centro, float larguraX, float alturaY)
        {
            int b = verts.Count;
            float hx = larguraX * 0.5f;
            float hy = alturaY * 0.5f;
            var branco = new Color32(255, 255, 255, 255);

            verts.Add(new Vector3(centro.x - hx, centro.y - hy, centro.z));
            verts.Add(new Vector3(centro.x - hx, centro.y + hy, centro.z));
            verts.Add(new Vector3(centro.x + hx, centro.y + hy, centro.z));
            verts.Add(new Vector3(centro.x + hx, centro.y - hy, centro.z));
            for (int i = 0; i < 4; i++) { normais.Add(Vector3.forward); cores.Add(branco); }
            uvs.Add(new Vector2(0f, 0f)); uvs.Add(new Vector2(0f, 1f));
            uvs.Add(new Vector2(1f, 1f)); uvs.Add(new Vector2(1f, 0f));
            tris.Add(b); tris.Add(b + 1); tris.Add(b + 2);
            tris.Add(b); tris.Add(b + 2); tris.Add(b + 3);
        }

        private static void SalvarPrefab(GameObject objeto, string caminho)
        {
            if (PrefabUtility.SaveAsPrefabAsset(objeto, caminho) == null)
                throw new InvalidOperationException($"{Marca} Falha ao salvar prefab em {caminho}.");
        }
    }
}

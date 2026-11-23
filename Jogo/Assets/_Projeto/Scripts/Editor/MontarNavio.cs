using System;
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

            Material matComum = ObterMaterialCorDeVertice();
            Material matAnel = ObterMaterialAnelImpacto();

            GarantirDefinicaoTier1();
            GarantirDefinicaoTier2();
            GarantirReceitaCanhao();
            GarantirEventosAudio();

            MontarPrefabBala(matComum);
            MontarPrefabAnel(matAnel);
            MontarPrefabParticula("FumacaCanhao", new Color(0.86f, 0.84f, 0.80f, 0.75f), 0.35f, 1.8f, 0.65f, 8);
            MontarPrefabParticula("BolhasNavio", new Color(0.84f, 0.96f, 1.0f, 0.80f), 0.22f, 2.2f, 0.90f, 10);
            MontarPrefabNavioTier1(matComum);
            MontarPrefabNavioTier2(matComum); // E11: navio médio com atiradores (MontarNavio.Tier2.cs)

            AssetDatabase.SaveAssets();
            Debug.Log($"{Marca} Navio pirata tier 1, definição, prefabs de pool e receita do canhão montados em {PastaPiratas}.");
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

        private static void MontarPrefabBala(Material matComum)
        {
            var raiz = new GameObject("BalaCanhaoPirata");
            try
            {
                GameObject visual = InstanciarFbxOuPlaceholder("BalaCanhao", matComum, Vector3.one * 0.30f, sombra: false, esfera: true);
                visual.transform.SetParent(raiz.transform, false);
                raiz.AddComponent<BalaCanhaoPirata>();
                SalvarPrefab(raiz, PastaPiratas + "BalaCanhaoPirata.prefab");
            }
            finally { Object.DestroyImmediate(raiz); }
        }

        private static void MontarPrefabAnel(Material matAnel)
        {
            var raiz = new GameObject("AnelImpacto");
            try
            {
                GameObject visual = InstanciarFbxOuPlaceholder("AnelImpacto", matAnel, new Vector3(3f, 0.04f, 3f), sombra: false);
                visual.transform.SetParent(raiz.transform, false);
                foreach (Renderer r in visual.GetComponentsInChildren<Renderer>(true))
                {
                    r.shadowCastingMode = ShadowCastingMode.Off;
                    r.receiveShadows = false;
                }
                raiz.AddComponent<AnelImpactoNavio>();
                SalvarPrefab(raiz, PastaPiratas + "AnelImpacto.prefab");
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

        private static void MontarPrefabNavioTier1(Material matComum)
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

                // 1. Casco visual + colisor sólido simples (camada Default)
                GameObject casco = InstanciarFbxOuPlaceholder("NavioPequeno_Casco", matComum, new Vector3(5.0f, 3.0f, 12.5f));
                casco.name = "Casco";
                casco.transform.SetParent(raiz.transform, false);

                var colisorCascoObj = new GameObject("ColisorCasco");
                colisorCascoObj.transform.SetParent(raiz.transform, false);
                var caixaCasco = colisorCascoObj.AddComponent<BoxCollider>();
                // Abaixo do convés (y <= 1,50) e dentro do costado: bloqueia nadador e tiros baixos sem tampar pontos fracos.
                caixaCasco.center = new Vector3(0f, 0.25f, 0f);
                caixaCasco.size = new Vector3(4.50f, 2.50f, 11.20f);

                // 2. PlataformaNavio: pisos (topo y = 1,60), amuradas nos 4 lados (altura ~0,95 m) e 2 pontos de subida.
                var platObj = new GameObject("Plataforma");
                platObj.transform.SetParent(raiz.transform, false);

                BoxCollider pisoConves = CriarCaixaDesligada(platObj.transform, "PisoConves", new Vector3(0f, 1.50f, -0.60f), new Vector3(4.40f, 0.20f, 9.60f));
                BoxCollider pisoProa = CriarCaixaDesligada(platObj.transform, "PisoProa", new Vector3(0f, 1.50f, 4.90f), new Vector3(2.20f, 0.20f, 1.80f));

                BoxCollider amuradaEstibordo = CriarCaixaDesligada(platObj.transform, "AmuradaEstibordo", new Vector3(2.30f, 2.05f, -0.60f), new Vector3(0.28f, 0.95f, 10.20f));
                BoxCollider amuradaBombordo = CriarCaixaDesligada(platObj.transform, "AmuradaBombordo", new Vector3(-2.30f, 2.05f, -0.60f), new Vector3(0.28f, 0.95f, 10.20f));
                BoxCollider amuradaPopa = CriarCaixaDesligada(platObj.transform, "AmuradaPopa", new Vector3(0f, 2.15f, -5.65f), new Vector3(4.60f, 1.15f, 0.36f));
                BoxCollider amuradaProa = CriarCaixaDesligada(platObj.transform, "AmuradaProa", new Vector3(0f, 2.15f, 5.65f), new Vector3(2.80f, 1.15f, 0.36f));
                BoxCollider bloqueioMastro = CriarCaixaDesligada(platObj.transform, "BloqueioMastro", new Vector3(0f, 2.20f, 0f), new Vector3(0.52f, 1.20f, 0.52f));

                // Pontos de subida no topo das escadas: +Z aponta para DENTRO do convés (0,6 m para dentro cai em x = ±1,94).
                Transform subidaEstibordo = CriarPonto(platObj.transform, "SubidaEstibordo", new Vector3(2.54f, 1.65f, 0f), Quaternion.Euler(0f, -90f, 0f));
                Transform subidaBombordo = CriarPonto(platObj.transform, "SubidaBombordo", new Vector3(-2.54f, 1.65f, 0f), Quaternion.Euler(0f, 90f, 0f));

                plataforma.Configurar(
                    new[] { pisoConves, pisoProa },
                    new[] { amuradaEstibordo, amuradaBombordo, amuradaPopa, amuradaProa, bloqueioMastro },
                    new[] { subidaEstibordo, subidaBombordo });

                // 3. Escadas de corda (laterais em ±2,54, y = 2,48, z = 0)
                MontarEscada(raiz.transform, "EscadaEstibordo", matComum, new Vector3(2.54f, 2.48f, 0f), 90f);
                MontarEscada(raiz.transform, "EscadaBombordo", matComum, new Vector3(-2.54f, 2.48f, 0f), -90f);

                // 4. Pontos fracos na ordem canônica: [0] Canhão Bombordo, [1] Canhão Estibordo, [2] Mastro, [3] Leme.
                PontoFracoNavio pfCanhaoBombordo = MontarCanhao(raiz.transform, "Canhao_Bombordo", 0, -1, matComum, new Vector3(-1.68f, 1.60f, 2.00f), -90f, out CanhaoPirata canhaoBombordo);
                PontoFracoNavio pfCanhaoEstibordo = MontarCanhao(raiz.transform, "Canhao_Estibordo", 1, 1, matComum, new Vector3(1.68f, 1.60f, 2.00f), 90f, out CanhaoPirata canhaoEstibordo);
                PontoFracoNavio pfMastro = MontarMastro(raiz.transform, 2, matComum, out GameObject bandeiraPirata, out GameObject bandeiraBranca, out Transform velaInteira, out Transform velaRasgada);
                PontoFracoNavio pfLeme = MontarLeme(raiz.transform, 3, matComum);

                // 5. Prancha de abordagem (desligada até ficar Abordável)
                PranchaAbordagem prancha = MontarPrancha(raiz.transform, matComum);

                // 6. Saque no convés (baú principal, barril e caixote)
                ContainerSaqueNavio bau = MontarBau(raiz.transform, matComum);
                ContainerSaqueNavio barril = MontarPropSaque(raiz.transform, "BarrilNavio", "barril", matComum, new Vector3(-1.35f, 1.60f, -4.25f), 0f, new Vector3(0.72f, 0.84f, 0.72f));
                ContainerSaqueNavio caixote = MontarPropSaque(raiz.transform, "CaixoteNavio", "caixote", matComum, new Vector3(1.25f, 1.60f, -4.15f), 16f, new Vector3(0.80f, 0.78f, 0.80f));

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

                SalvarPrefab(raiz, PastaPiratas + "NavioPirata_T1.prefab");
            }
            finally { Object.DestroyImmediate(raiz); }
        }

        private static void MontarEscada(Transform pai, string nome, Material mat, Vector3 pos, float rotY)
        {
            GameObject escada = InstanciarFbxOuPlaceholder("EscadaCorda", mat, new Vector3(0.75f, 2.50f, 0.12f), sombra: false);
            escada.name = nome;
            escada.transform.SetParent(pai, false);
            escada.transform.localPosition = pos;
            escada.transform.localRotation = Quaternion.Euler(0f, rotY, 0f);
        }

        private static PontoFracoNavio MontarCanhao(
            Transform pai, string nome, int indice, int lado, Material mat, Vector3 pos, float rotY,
            out CanhaoPirata canhao)
        {
            var obj = new GameObject(nome);
            obj.transform.SetParent(pai, false);
            obj.transform.localPosition = pos;
            obj.transform.localRotation = Quaternion.Euler(0f, rotY, 0f);

            GameObject inteiro = InstanciarFbxOuPlaceholder("CanhaoNavio", mat, new Vector3(0.85f, 0.90f, 1.50f));
            inteiro.name = "Inteiro";
            inteiro.transform.SetParent(obj.transform, false);

            GameObject quebrado = InstanciarFbxOuPlaceholder("CanhaoNavioQuebrado", mat, new Vector3(0.90f, 0.55f, 1.35f));
            quebrado.name = "Quebrado";
            quebrado.transform.SetParent(obj.transform, false);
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
            Transform pai, int indice, Material mat,
            out GameObject bandeiraPirata, out GameObject bandeiraBranca,
            out Transform velaInteira, out Transform velaRasgada)
        {
            var obj = new GameObject("Mastro");
            obj.transform.SetParent(pai, false);
            obj.transform.localPosition = new Vector3(0f, 1.60f, 0f);

            // O poste do mastro fica sempre visível para segurar as bandeiras; a vela troca para a rasgada ao quebrar.
            GameObject poste = InstanciarFbxOuPlaceholder("NavioPequeno_Mastro", mat, new Vector3(0.45f, 8.60f, 0.45f));
            poste.name = "Poste";
            poste.transform.SetParent(obj.transform, false);

            GameObject vInteira = InstanciarFbxOuPlaceholder("NavioPequeno_Vela", mat, new Vector3(4.60f, 4.20f, 0.40f));
            vInteira.name = "VelaInteira";
            vInteira.transform.SetParent(obj.transform, false);
            vInteira.transform.localPosition = new Vector3(0f, 6.00f, 0.28f);
            velaInteira = vInteira.transform;

            GameObject vRasgada = InstanciarFbxOuPlaceholder("NavioPequeno_VelaRasgada", mat, new Vector3(4.20f, 2.20f, 0.40f));
            vRasgada.name = "VelaRasgada";
            vRasgada.transform.SetParent(obj.transform, false);
            vRasgada.transform.localPosition = new Vector3(0f, 6.00f, 0.28f);
            vRasgada.SetActive(false);
            velaRasgada = vRasgada.transform;

            bandeiraPirata = InstanciarFbxOuPlaceholder("BandeiraPirata", mat, new Vector3(0.08f, 0.90f, 1.50f), sombra: false);
            bandeiraPirata.name = "BandeiraPirata";
            bandeiraPirata.transform.SetParent(obj.transform, false);
            bandeiraPirata.transform.localPosition = new Vector3(0f, 8.40f, -0.09f);

            bandeiraBranca = InstanciarFbxOuPlaceholder("BandeiraBranca", mat, new Vector3(0.08f, 0.90f, 1.50f), sombra: false);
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
            obj.transform.localPosition = new Vector3(0f, 0f, -6.22f);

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

        private static PranchaAbordagem MontarPrancha(Transform pai, Material mat)
        {
            var obj = new GameObject("PranchaAbordagem");
            obj.transform.SetParent(pai, false);
            obj.transform.localPosition = new Vector3(4.5f, 2.0f, 0f);

            GameObject visual = InstanciarFbxOuPlaceholder("Prancha", mat, new Vector3(0.85f, 0.12f, 6.0f));
            visual.name = "Visual";
            visual.transform.SetParent(obj.transform, false);

            Transform pontaConves = CriarPonto(obj.transform, "PontaConves", new Vector3(0f, 0.30f, -2.20f), Quaternion.identity);
            Transform pontaJangada = CriarPonto(obj.transform, "PontaJangada", new Vector3(0f, 0.30f, 2.20f), Quaternion.identity);

            var prancha = obj.AddComponent<PranchaAbordagem>();
            prancha.ConfigurarPrefab(pontaConves, pontaJangada);
            obj.SetActive(false);
            return prancha;
        }

        private static ContainerSaqueNavio MontarBau(Transform pai, Material mat)
        {
            var obj = new GameObject("BauNavio");
            obj.transform.SetParent(pai, false);
            obj.transform.localPosition = new Vector3(0f, 1.60f, -4.65f);

            GameObject baseBau = InstanciarFbxOuPlaceholder("BauNavio_Base", mat, new Vector3(0.95f, 0.45f, 0.62f));
            baseBau.name = "Base";
            baseBau.transform.SetParent(obj.transform, false);

            var pivTampa = new GameObject("Tampa").transform;
            pivTampa.SetParent(obj.transform, false);
            pivTampa.localPosition = new Vector3(0f, 0.44f, -0.30f);

            GameObject malhaTampa = InstanciarFbxOuPlaceholder("BauNavio_Tampa", mat, new Vector3(0.95f, 0.25f, 0.62f));
            malhaTampa.name = "MalhaTampa";
            malhaTampa.transform.SetParent(pivTampa, false);

            var col = obj.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, 0.35f, 0f);
            col.size = new Vector3(0.98f, 0.70f, 0.66f);

            var saque = obj.AddComponent<ContainerSaqueNavio>();
            saque.ConfigurarPrefab("bau", principal: true, tampaBau: pivTampa);
            return saque;
        }

        private static ContainerSaqueNavio MontarPropSaque(
            Transform pai, string nomeFbx, string idContainer, Material mat, Vector3 pos, float rotY, Vector3 tamanhoCaixa)
        {
            var obj = new GameObject(nomeFbx);
            obj.transform.SetParent(pai, false);
            obj.transform.localPosition = pos;
            obj.transform.localRotation = Quaternion.Euler(0f, rotY, 0f);

            GameObject visual = InstanciarFbxOuPlaceholder(nomeFbx, mat, tamanhoCaixa);
            visual.name = "Visual";
            visual.transform.SetParent(obj.transform, false);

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

        private static Material ObterMaterialCorDeVertice()
        {
            string caminho = Raiz + "/Materiais/CorDeVertice.mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(caminho);
            if (mat != null) return mat;

            Shader shader = Shader.Find("Jogo/Toon") ?? AssetDatabase.LoadAssetAtPath<Shader>(Raiz + "/Shaders/Toon.shader");
            if (shader == null) throw new InvalidOperationException($"{Marca} Falta o shader Jogo/Toon e o material CorDeVertice.mat.");
            mat = new Material(shader) { name = "CorDeVertice" };
            AssetDatabase.CreateAsset(mat, caminho);
            return mat;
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
            Color perigo = TemaUI.Perigo;
            mat.SetColor("_CorBase", perigo);
            mat.SetColor("_CorBrilho", Color.Lerp(perigo, Color.white, 0.35f));
            mat.SetFloat("_Intensidade", 1.45f);
            mat.SetFloat("_RuidoForca", 0.25f);
            mat.SetFloat("_PulsoVelocidade", 4.0f);
            mat.SetFloat("_PulsoAmplitude", 0.12f);
            mat.SetFloat("_BordaForca", 0.25f);
            mat.SetFloat("_Cull", (float)CullMode.Off);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static void SalvarPrefab(GameObject objeto, string caminho)
        {
            if (PrefabUtility.SaveAsPrefabAsset(objeto, caminho) == null)
                throw new InvalidOperationException($"{Marca} Falha ao salvar prefab em {caminho}.");
        }
    }
}

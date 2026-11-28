using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Jogo.Ferramentas
{
    /// <summary>
    /// M1 — Importador seletivo dos pacotes CC0 externos (KayKit Dungeon Pack 1.1, KayKit Resource Bits 1.0
    /// e Quaternius Ultimate Stylized Nature Pack) já extraídos em <c>Arte/Fontes/Pacotes/</c> e registrados
    /// no <c>CREDITOS.md</c>.
    ///
    /// Copia SOMENTE os <c>.fbx</c> escolhidos (e as texturas-paleta <c>.png</c> do KayKit) para
    /// <c>Assets/_Projeto/Modelos/KayKit/</c> e <c>Assets/_Projeto/Modelos/Quaternius/</c>, configura os
    /// importadores (sem materiais extraídos, sem animação/câmera/luz, sem colisor automático, compressão média)
    /// e cria UM material <c>Jogo/Toon</c> compartilhado por bioma usando a textura-paleta do KayKit.
    ///
    /// Uso pelo terminal:
    ///   ferramentas\rodar-no-unity.ps1 -Metodo Jogo.Ferramentas.ImportarPacotesCC0.Importar
    /// </summary>
    public static class ImportarPacotesCC0
    {
        private const string Marca = "[ImportarPacotesCC0]";
        private const string Raiz = "Assets/_Projeto";

        public const string PastaKayKitDungeon = Raiz + "/Modelos/KayKit/Dungeon";
        public const string PastaKayKitResourceBits = Raiz + "/Modelos/KayKit/ResourceBits";
        public const string PastaQuaterniusNature = Raiz + "/Modelos/Quaternius/Nature";
        public const string PastaKenneySurvival = Raiz + "/Modelos/Kenney/survival-kit";
        public const string PastaKenneyPirate = Raiz + "/Modelos/Kenney/pirate-kit";
        public const string PastaKenneyNature = Raiz + "/Modelos/Kenney/nature-kit";

        public const string CaminhoTexturaDungeon = PastaKayKitDungeon + "/Textures/dungeon_texture.png";
        public const string CaminhoTexturaResourceBits = PastaKayKitResourceBits + "/Textures/resource_bits_texture.png";
        public const string CaminhoTexturaKenneySurvival = PastaKenneySurvival + "/Textures/colormap.png";
        public const string CaminhoTexturaKenneyPirate = PastaKenneyPirate + "/Textures/colormap.png";
        public const string CaminhoMatKayKitCaverna = Raiz + "/Materiais/Caverna/KayKit_Caverna.mat";
        public const string CaminhoMatKayKitSavana = Raiz + "/Materiais/Savana/KayKit_Savana.mat";
        public const string CaminhoMatKayKitPirata = Raiz + "/Materiais/IlhaPirata/KayKit_Pirata.mat";
        public const string CaminhoMatKayKitVulcao = Raiz + "/Materiais/Vulcao/KayKit_Vulcao.mat";
        public const string CaminhoMatKenneySurvival = Raiz + "/Materiais/Kenney_survival-kit.mat";
        public const string CaminhoMatKenneyPirate = Raiz + "/Materiais/Kenney_pirate-kit.mat";

        private const string RelOrigemDungeon = "kaykit_dungeon-pack/KayKit_Dungeon_Pack_1.1_FREE/Assets/fbx(unity)";
        private const string RelOrigemResourceBits = "kaykit_resource-bits/KayKit_ResourceBits_1.0_FREE/Assets/fbx";
        private const string RelOrigemQuaterniusNature = "quaternius_ultimate-stylized-nature/FBX";
        private const string RelOrigemKenneySurvival = "kenney_survival-kit/Models/FBX format";
        private const string RelOrigemKenneyPirate = "kenney_pirate-kit/Models/FBX format";
        private const string RelOrigemKenneyNature = "kenney_nature-kit/Models/FBX format";

        // Lista fechada dos FBX escolhidos do KayKit Dungeon Pack 1.1 (tochas, braseiros, vigas, pedras, muros, escadas e props).
        public static readonly string[] ArquivosKayKitDungeon =
        {
            "torch_mounted",
            "torch_lit",
            "torch",
            "column",
            "pillar",
            "pillar_decorated",
            "wall_doorway_scaffold",
            "wall_scaffold",
            "wall_corner_scaffold",
            "floor_wood_small",
            "floor_wood_large",
            "rubble_large",
            "rubble_half",
            "barrel_large",
            "barrel_small",
            "box_large",
            "box_small",
            "crates_stacked",
            "keg",
            "barrier",
            // M1-06: ruínas da Pirata, totens da Savana, escadaria e ruína do Vulcão.
            "wall",
            "wall_broken",
            "wall_cracked",
            "wall_arched",
            "wall_doorway",
            "wall_corner",
            "wall_corner_small",
            "wall_half",
            "wall_endcap",
            "wall_gated",
            "wall_archedwindow_open",
            "stairs",
            "stairs_wide",
            "stairs_wood",
            "floor_tile_large",
            "banner_patternA_red",
            "banner_patternA_blue",
        };

        // Lista fechada dos FBX escolhidos do KayKit Resource Bits 1.0 (toras/vigas de madeira).
        public static readonly string[] ArquivosKayKitResourceBits =
        {
            "Wood_Log_A",
            "Wood_Log_B",
        };

        // Lista fechada dos FBX escolhidos do Quaternius Ultimate Stylized Nature Pack (rochedos estilizados).
        public static readonly string[] ArquivosQuaterniusNature =
        {
            "Rock_1",
            "Rock_2",
            "Rock_3",
            "Rock_4",
            "Rock_5",
        };

        // M1-06: peças extras do Kenney Survival Kit (acampamento/cerca da Savana, 1 material compartilhado).
        public static readonly string[] ArquivosKenneySurvivalExtras =
        {
            "tent-canvas",
            "tent-canvas-half",
            "signpost",
            "structure",
            "structure-roof",
            "fence",
            "fence-doorway",
            "campfire-stand",
            "campfire-pit",
            "bedroll",
            "bucket",
        };

        // M1-06: peças extras do Kenney Pirate Kit (cais quebrado, barco e palmeiras detalhadas, 1 material compartilhado).
        public static readonly string[] ArquivosKenneyPirateExtras =
        {
            "structure-platform-dock",
            "structure-platform-dock-small",
            "structure-platform",
            "structure-roof",
            "boat-row-small",
            "palm-detailed-bend",
            "palm-detailed-straight",
            "palm-bend",
            "palm-straight",
        };

        // M1-06: folhagem sólida do Kenney Nature Kit (assada em cor de vértice por bioma -> usa CorDeVertice.mat).
        public static readonly string[] ArquivosKenneyNatureExtras =
        {
            "plant_bush",
            "plant_bushLarge",
            "grass_large",
        };

        [MenuItem("Jogo/Importar pacotes CC0 (M1)", priority = 45)]
        public static void Importar()
        {
            string raizPacotes = Path.GetFullPath(Path.Combine(Application.dataPath, "../../Arte/Fontes/Pacotes"));
            string origemDungeon = Path.Combine(raizPacotes, RelOrigemDungeon);
            string origemResourceBits = Path.Combine(raizPacotes, RelOrigemResourceBits);
            string origemQuaternius = Path.Combine(raizPacotes, RelOrigemQuaterniusNature);
            string origemKenneySurvival = Path.Combine(raizPacotes, RelOrigemKenneySurvival);
            string origemKenneyPirate = Path.Combine(raizPacotes, RelOrigemKenneyPirate);
            string origemKenneyNature = Path.Combine(raizPacotes, RelOrigemKenneyNature);

            // 1. Valida todos os arquivos de origem antes de copiar qualquer coisa.
            ValidarArquivoOrigem(Path.Combine(origemDungeon, "dungeon_texture.png"));
            for (int i = 0; i < ArquivosKayKitDungeon.Length; i++)
                ValidarArquivoOrigem(Path.Combine(origemDungeon, ArquivosKayKitDungeon[i] + ".fbx"));

            ValidarArquivoOrigem(Path.Combine(origemResourceBits, "resource_bits_texture.png"));
            for (int i = 0; i < ArquivosKayKitResourceBits.Length; i++)
                ValidarArquivoOrigem(Path.Combine(origemResourceBits, ArquivosKayKitResourceBits[i] + ".fbx"));

            for (int i = 0; i < ArquivosQuaterniusNature.Length; i++)
                ValidarArquivoOrigem(Path.Combine(origemQuaternius, ArquivosQuaterniusNature[i] + ".fbx"));

            ValidarArquivoOrigem(Path.Combine(origemKenneySurvival, "Textures/colormap.png"));
            for (int i = 0; i < ArquivosKenneySurvivalExtras.Length; i++)
                ValidarArquivoOrigem(Path.Combine(origemKenneySurvival, ArquivosKenneySurvivalExtras[i] + ".fbx"));

            ValidarArquivoOrigem(Path.Combine(origemKenneyPirate, "Textures/colormap.png"));
            for (int i = 0; i < ArquivosKenneyPirateExtras.Length; i++)
                ValidarArquivoOrigem(Path.Combine(origemKenneyPirate, ArquivosKenneyPirateExtras[i] + ".fbx"));

            for (int i = 0; i < ArquivosKenneyNatureExtras.Length; i++)
                ValidarArquivoOrigem(Path.Combine(origemKenneyNature, ArquivosKenneyNatureExtras[i] + ".fbx"));

            Shader shaderToon = Shader.Find("Jogo/Toon")
                ?? AssetDatabase.LoadAssetAtPath<Shader>(Raiz + "/Shaders/Toon.shader");
            if (shaderToon == null)
                throw new InvalidOperationException($"{Marca} Shader 'Jogo/Toon' não encontrado.");

            GarantirPasta(PastaKayKitDungeon + "/Textures");
            GarantirPasta(PastaKayKitResourceBits + "/Textures");
            GarantirPasta(PastaQuaterniusNature);
            GarantirPasta(PastaKenneySurvival + "/Textures");
            GarantirPasta(PastaKenneyPirate + "/Textures");
            GarantirPasta(PastaKenneyNature);
            GarantirPasta(Raiz + "/Materiais/Caverna");
            GarantirPasta(Raiz + "/Materiais/Savana");
            GarantirPasta(Raiz + "/Materiais/IlhaPirata");
            GarantirPasta(Raiz + "/Materiais/Vulcao");

            // 2. Copia e configura as texturas-paleta UV do KayKit e Kenney.
            CopiarEImportar(Path.Combine(origemDungeon, "dungeon_texture.png"), CaminhoTexturaDungeon);
            ConfigurarTexturaPaleta(CaminhoTexturaDungeon, maxTamanhoAndroid: 1024);

            CopiarEImportar(Path.Combine(origemResourceBits, "resource_bits_texture.png"), CaminhoTexturaResourceBits);
            ConfigurarTexturaPaleta(CaminhoTexturaResourceBits, maxTamanhoAndroid: 512);

            CopiarEImportar(Path.Combine(origemKenneySurvival, "Textures/colormap.png"), CaminhoTexturaKenneySurvival);
            CopiarEImportar(Path.Combine(origemKenneyPirate, "Textures/colormap.png"), CaminhoTexturaKenneyPirate);

            // 3. Copia e configura somente os FBX escolhidos.
            int totalFbx = 0;
            for (int i = 0; i < ArquivosKayKitDungeon.Length; i++)
            {
                string nome = ArquivosKayKitDungeon[i];
                string destino = PastaKayKitDungeon + "/" + nome + ".fbx";
                CopiarEImportar(Path.Combine(origemDungeon, nome + ".fbx"), destino);
                ConfigurarImportadorFbx(destino);
                totalFbx++;
            }

            for (int i = 0; i < ArquivosKayKitResourceBits.Length; i++)
            {
                string nome = ArquivosKayKitResourceBits[i];
                string destino = PastaKayKitResourceBits + "/" + nome + ".fbx";
                CopiarEImportar(Path.Combine(origemResourceBits, nome + ".fbx"), destino);
                ConfigurarImportadorFbx(destino);
                totalFbx++;
            }

            for (int i = 0; i < ArquivosQuaterniusNature.Length; i++)
            {
                string nome = ArquivosQuaterniusNature[i];
                string destino = PastaQuaterniusNature + "/" + nome + ".fbx";
                CopiarEImportar(Path.Combine(origemQuaternius, nome + ".fbx"), destino);
                ConfigurarImportadorFbx(destino);
                totalFbx++;
            }

            for (int i = 0; i < ArquivosKenneySurvivalExtras.Length; i++)
            {
                string nome = ArquivosKenneySurvivalExtras[i];
                string destino = PastaKenneySurvival + "/" + nome + ".fbx";
                CopiarEImportar(Path.Combine(origemKenneySurvival, nome + ".fbx"), destino);
                ConfigurarImportadorFbx(destino);
                totalFbx++;
            }

            for (int i = 0; i < ArquivosKenneyPirateExtras.Length; i++)
            {
                string nome = ArquivosKenneyPirateExtras[i];
                string destino = PastaKenneyPirate + "/" + nome + ".fbx";
                CopiarEImportar(Path.Combine(origemKenneyPirate, nome + ".fbx"), destino);
                ConfigurarImportadorFbx(destino);
                totalFbx++;
            }

            for (int i = 0; i < ArquivosKenneyNatureExtras.Length; i++)
            {
                string nome = ArquivosKenneyNatureExtras[i];
                string destino = PastaKenneyNature + "/" + nome + ".fbx";
                CopiarEImportar(Path.Combine(origemKenneyNature, nome + ".fbx"), destino);
                ConfigurarImportadorFbx(destino);
                totalFbx++;
            }

            // 4. Cria UM material Jogo/Toon por bioma usando a textura-paleta do KayKit (+ materiais Kenney se ausentes).
            Texture2D texDungeon = AssetDatabase.LoadAssetAtPath<Texture2D>(CaminhoTexturaDungeon);
            if (texDungeon == null)
                throw new InvalidOperationException($"{Marca} Falha ao carregar {CaminhoTexturaDungeon}.");

            ObterOuCriarMaterialKayKitBioma(
                CaminhoMatKayKitCaverna,
                "KayKit_Caverna",
                shaderToon,
                texDungeon,
                corBase: new Color(0.88f, 0.90f, 0.94f, 1f),
                corSombra: new Color(0.54f, 0.58f, 0.78f, 1f),
                suavidade: 0.10f,
                bordaForca: 0.10f);

            ObterOuCriarMaterialKayKitBioma(
                CaminhoMatKayKitSavana,
                "KayKit_Savana",
                shaderToon,
                texDungeon,
                // M1-03: mais claro que a textura escura do KayKit, para as ruínas lerem como arenito contra a areia.
                corBase: new Color(1.20f, 1.08f, 0.88f, 1f),
                corSombra: new Color(0.76f, 0.60f, 0.50f, 1f),
                suavidade: 0.08f,
                bordaForca: 0.12f);

            ObterOuCriarMaterialKayKitBioma(
                CaminhoMatKayKitPirata,
                "KayKit_Pirata",
                shaderToon,
                texDungeon,
                corBase: new Color(0.98f, 0.95f, 0.87f, 1f),
                corSombra: new Color(0.56f, 0.60f, 0.72f, 1f),
                suavidade: 0.09f,
                bordaForca: 0.12f);

            ObterOuCriarMaterialKayKitBioma(
                CaminhoMatKayKitVulcao,
                "KayKit_Vulcao",
                shaderToon,
                texDungeon,
                // M1-03: a textura KayKit já é cinza-escura; com base 0,56 as ruínas ficavam pretas (ilegíveis no
                // Baixo, sem bloom). Basalto cinza com sombra arroxeada clara e borda quente do reflexo da lava.
                corBase: new Color(0.96f, 0.87f, 0.82f, 1f),
                corSombra: new Color(0.54f, 0.45f, 0.50f, 1f),
                suavidade: 0.10f,
                bordaForca: 0.16f);

            GarantirMaterialKenneyPadrao(CaminhoMatKenneySurvival, "Kenney_survival-kit", shaderToon, CaminhoTexturaKenneySurvival);
            GarantirMaterialKenneyPadrao(CaminhoMatKenneyPirate, "Kenney_pirate-kit", shaderToon, CaminhoTexturaKenneyPirate);

            AssetDatabase.SaveAssets();
            Debug.Log($"{Marca} Concluído: {totalFbx} FBX copiados/configurados, texturas-paleta e materiais Jogo/Toon por bioma atualizados.");
        }

        /// <summary>
        /// Garante que os ativos do importador existam no projeto; se faltar algum, roda <see cref="Importar"/>.
        /// </summary>
        public static void GarantirImportados()
        {
            if (AssetDatabase.LoadAssetAtPath<Material>(CaminhoMatKayKitCaverna) != null
                && AssetDatabase.LoadAssetAtPath<Material>(CaminhoMatKayKitSavana) != null
                && AssetDatabase.LoadAssetAtPath<Material>(CaminhoMatKayKitPirata) != null
                && AssetDatabase.LoadAssetAtPath<Material>(CaminhoMatKayKitVulcao) != null
                && AssetDatabase.LoadAssetAtPath<Material>(CaminhoMatKenneySurvival) != null
                && AssetDatabase.LoadAssetAtPath<Material>(CaminhoMatKenneyPirate) != null
                && AssetDatabase.LoadAssetAtPath<GameObject>(CaminhoFbxDungeon("torch_mounted")) != null
                && AssetDatabase.LoadAssetAtPath<GameObject>(CaminhoFbxDungeon("wall_doorway_scaffold")) != null
                && AssetDatabase.LoadAssetAtPath<GameObject>(CaminhoFbxDungeon("wall_broken")) != null
                && AssetDatabase.LoadAssetAtPath<GameObject>(CaminhoFbxDungeon("stairs_wide")) != null
                && AssetDatabase.LoadAssetAtPath<GameObject>(CaminhoFbxQuaternius("Rock_1")) != null
                && AssetDatabase.LoadAssetAtPath<GameObject>(CaminhoFbxKenneySurvival("tent-canvas")) != null
                && AssetDatabase.LoadAssetAtPath<GameObject>(CaminhoFbxKenneyPirate("structure-platform-dock")) != null
                && AssetDatabase.LoadAssetAtPath<GameObject>(CaminhoFbxKenneyNature("plant_bush")) != null)
            {
                return;
            }
            Importar();
        }

        public static string CaminhoFbxDungeon(string nomeSemExtensao) =>
            PastaKayKitDungeon + "/" + nomeSemExtensao + ".fbx";

        public static string CaminhoFbxResourceBits(string nomeSemExtensao) =>
            PastaKayKitResourceBits + "/" + nomeSemExtensao + ".fbx";

        public static string CaminhoFbxQuaternius(string nomeSemExtensao) =>
            PastaQuaterniusNature + "/" + nomeSemExtensao + ".fbx";

        public static string CaminhoFbxKenneySurvival(string nomeSemExtensao) =>
            PastaKenneySurvival + "/" + nomeSemExtensao + ".fbx";

        public static string CaminhoFbxKenneyPirate(string nomeSemExtensao) =>
            PastaKenneyPirate + "/" + nomeSemExtensao + ".fbx";

        public static string CaminhoFbxKenneyNature(string nomeSemExtensao) =>
            PastaKenneyNature + "/" + nomeSemExtensao + ".fbx";

        private static void GarantirMaterialKenneyPadrao(string caminhoMaterial, string nomeMaterial,
            Shader shaderToon, string caminhoTextura)
        {
            if (AssetDatabase.LoadAssetAtPath<Material>(caminhoMaterial) != null)
                return;
            Texture2D tex = AssetDatabase.LoadAssetAtPath<Texture2D>(caminhoTextura);
            if (tex == null)
                throw new InvalidOperationException($"{Marca} Textura Kenney ausente: {caminhoTextura}");
            GarantirPasta(Raiz + "/Materiais");
            var mat = new Material(shaderToon) { name = nomeMaterial };
            AssetDatabase.CreateAsset(mat, caminhoMaterial);
            mat.shader = shaderToon;
            mat.SetTexture("_BaseMap", tex);
            mat.SetColor("_BaseColor", Color.white);
            mat.SetFloat("_Suavidade", 0.10f);
            mat.enableInstancing = true;
            EditorUtility.SetDirty(mat);
        }

        public static Material ObterOuCriarMaterialKayKitBioma(
            string caminhoMaterial,
            string nomeMaterial,
            Shader shaderToon,
            Texture2D texturaPaleta,
            Color corBase,
            Color corSombra,
            float suavidade,
            float bordaForca)
        {
            int barra = caminhoMaterial.LastIndexOf('/');
            if (barra > 0) GarantirPasta(caminhoMaterial.Substring(0, barra));

            Material mat = AssetDatabase.LoadAssetAtPath<Material>(caminhoMaterial);
            if (mat == null)
            {
                mat = new Material(shaderToon) { name = nomeMaterial };
                AssetDatabase.CreateAsset(mat, caminhoMaterial);
            }

            mat.shader = shaderToon;
            mat.SetTexture("_BaseMap", texturaPaleta);
            mat.SetColor("_BaseColor", corBase);
            mat.SetColor("_CorSombra", corSombra);
            mat.SetFloat("_Suavidade", suavidade);
            mat.SetFloat("_BordaForca", bordaForca);
            mat.enableInstancing = true;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static void ValidarArquivoOrigem(string caminhoAbsoluto)
        {
            if (!File.Exists(caminhoAbsoluto))
                throw new FileNotFoundException($"{Marca} Arquivo CC0 de origem ausente: {caminhoAbsoluto}", caminhoAbsoluto);
        }

        private static void CopiarEImportar(string origemAbsoluta, string destinoAsset)
        {
            string destinoAbsoluto = Path.GetFullPath(Path.Combine(Application.dataPath, "..", destinoAsset));
            string pasta = Path.GetDirectoryName(destinoAbsoluto);
            if (!string.IsNullOrEmpty(pasta)) Directory.CreateDirectory(pasta);

            bool precisaCopiar = !File.Exists(destinoAbsoluto)
                || new FileInfo(origemAbsoluta).Length != new FileInfo(destinoAbsoluto).Length;
            if (precisaCopiar)
                File.Copy(origemAbsoluta, destinoAbsoluto, overwrite: true);

            AssetDatabase.ImportAsset(destinoAsset,
                ImportAssetOptions.ForceSynchronousImport | ImportAssetOptions.ForceUpdate);
        }

        private static void ConfigurarImportadorFbx(string caminhoFbx)
        {
            var importador = AssetImporter.GetAtPath(caminhoFbx) as ModelImporter;
            if (importador == null)
                throw new InvalidOperationException($"{Marca} ModelImporter não encontrado para {caminhoFbx}");

            bool mudou = !Mathf.Approximately(importador.globalScale, 1f)
                || !importador.useFileScale
                || importador.importCameras
                || importador.importLights
                || importador.importAnimation
                || importador.animationType != ModelImporterAnimationType.None
                || importador.importNormals != ModelImporterNormals.Import
                || importador.materialImportMode != ModelImporterMaterialImportMode.None
                || importador.materialLocation != ModelImporterMaterialLocation.InPrefab
                || importador.isReadable
                || importador.meshCompression != ModelImporterMeshCompression.Medium
                || importador.addCollider;

            if (!mudou) return;

            importador.globalScale = 1f;
            importador.useFileScale = true;
            importador.importCameras = false;
            importador.importLights = false;
            importador.importAnimation = false;
            importador.animationType = ModelImporterAnimationType.None;
            importador.importNormals = ModelImporterNormals.Import;
            importador.materialImportMode = ModelImporterMaterialImportMode.None;
            importador.materialLocation = ModelImporterMaterialLocation.InPrefab;
            importador.isReadable = false;
            importador.meshCompression = ModelImporterMeshCompression.Medium;
            importador.addCollider = false;
            importador.SaveAndReimport();
        }

        private static void ConfigurarTexturaPaleta(string caminhoTextura, int maxTamanhoAndroid)
        {
            var importador = AssetImporter.GetAtPath(caminhoTextura) as TextureImporter;
            if (importador == null)
                throw new InvalidOperationException($"{Marca} TextureImporter não encontrado para {caminhoTextura}");

            importador.textureType = TextureImporterType.Default;
            importador.sRGBTexture = true;
            importador.wrapMode = TextureWrapMode.Clamp;
            importador.filterMode = FilterMode.Bilinear;
            importador.mipmapEnabled = true;
            importador.alphaSource = TextureImporterAlphaSource.None;
            importador.textureCompression = TextureImporterCompression.Compressed;
            importador.maxTextureSize = maxTamanhoAndroid;

            TextureImporterPlatformSettings android = importador.GetPlatformTextureSettings("Android");
            android.overridden = true;
            android.maxTextureSize = maxTamanhoAndroid;
            android.format = TextureImporterFormat.ASTC_6x6;
            android.textureCompression = TextureImporterCompression.Compressed;
            importador.SetPlatformTextureSettings(android);

            importador.SaveAndReimport();
        }

        private static void GarantirPasta(string caminho)
        {
            if (AssetDatabase.IsValidFolder(caminho)) return;
            int barra = caminho.LastIndexOf('/');
            string pai = caminho.Substring(0, barra);
            GarantirPasta(pai);
            AssetDatabase.CreateFolder(pai, caminho.Substring(barra + 1));
        }
    }
}

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

namespace Jogo.Ferramentas
{
    public enum PacoteKayKit { Dungeon, ResourceBits, ForestNature, MedievalHexagon, HalloweenBits, RPGTools, FantasyWeapons, Skeletons, Adventurers }

    /// <summary>Importação de editor, determinística e sem dependências em Resources.</summary>
    public static class ImportarPacotesKayKit
    {
        public const string PastaModelos = "Assets/_Projeto/Modelos/KayKit";
        public const string PastaMateriais = "Assets/_Projeto/Materiais/KayKit";
        public const string CaminhoAtlas = PastaMateriais + "/KayKit_Atlas.png";
        public const string CaminhoMatItens = PastaMateriais + "/KayKit_Itens.mat";
        public const int TamanhoAtlas = 2048;
        public const int TamanhoCelula = 512;
        public const int MargemCelula = 4;
        internal const string Versao = "KayKit-A1-A7-v3";
        private static bool importando;

        // Índices explícitos: nunca ordenar esta tabela nem usar a ordem de descoberta dos arquivos.
        public sealed class Paleta
        {
            public readonly PacoteKayKit Pacote;
            public readonly string Textura;
            public readonly string MaterialOriginal;
            public readonly int Celula;
            public Paleta(PacoteKayKit pacote, string textura, string material, int celula)
            { Pacote = pacote; Textura = textura; MaterialOriginal = material; Celula = celula; }
        }

        public static readonly Paleta[] Paletas =
        {
            new Paleta(PacoteKayKit.Dungeon, "dungeon_texture", "texture", 0),
            new Paleta(PacoteKayKit.ResourceBits, "resource_bits_texture", "resource", 1),
            new Paleta(PacoteKayKit.ForestNature, "forest_texture", "forest", 2),
            new Paleta(PacoteKayKit.MedievalHexagon, "hexagons_medieval", "hexagons_medieval", 3),
            new Paleta(PacoteKayKit.HalloweenBits, "halloweenbits_texture", "halloweenbits", 4),
            new Paleta(PacoteKayKit.RPGTools, "tools_bits_texture", "tools", 5),
            new Paleta(PacoteKayKit.FantasyWeapons, "weapons_bits_texture", "weapons", 6),
            new Paleta(PacoteKayKit.RPGTools, "tools_bits_blueprint", "tools_blueprint", 7),
            new Paleta(PacoteKayKit.RPGTools, "tools_bits_map", "tools_map", 8),
            new Paleta(PacoteKayKit.RPGTools, "tools_bits_map_empty", "tools_map_empty", 9),
            new Paleta(PacoteKayKit.Adventurers, "barbarian_texture", "barbarian", 10),
            new Paleta(PacoteKayKit.Adventurers, "knight_texture", "knight", 11),
            new Paleta(PacoteKayKit.Adventurers, "mage_texture", "mage", 12),
            new Paleta(PacoteKayKit.Adventurers, "ranger_texture", "ranger", 13),
            new Paleta(PacoteKayKit.Adventurers, "rogue_texture", "rogue", 14),
            new Paleta(PacoteKayKit.Skeletons, "skeleton_texture", "skeleton", 15)
        };

        private static readonly string[] PastasOrigem =
        {
            "kaykit_dungeon-pack", "kaykit_resource-bits", "kaykit_forest-nature",
            "kaykit_medieval-hexagon", "kaykit_halloween-bits", "kaykit_rpg-tools",
            "kaykit_fantasy-weapons", "kaykit_skeletons", "kaykit_adventurers"
        };

        public static string CaminhoFbx(PacoteKayKit pacote, string nome)
        {
            if (string.IsNullOrWhiteSpace(nome) || nome.IndexOfAny(new[] { '/', '\\', '.' }) >= 0)
                throw new ArgumentException("Use o nome original do modelo, sem pasta nem extensão.", nameof(nome));
            return PastaModelos + "/" + pacote + "/" + nome + ".fbx";
        }

        public static GameObject CarregarFbx(PacoteKayKit pacote, string nome)
        {
            string caminho = CaminhoFbx(pacote, nome);
            return AssetDatabase.LoadAssetAtPath<GameObject>(caminho)
                ?? throw new FileNotFoundException("KayKit ausente: " + caminho + ". Rode ImportarPacotesKayKit.GarantirImportados.", caminho);
        }

        public static Rect RetanguloCelula(int celula)
        {
            float inicioX = (celula % 4) * TamanhoCelula + MargemCelula + 0.5f;
            float inicioY = (celula / 4) * TamanhoCelula + MargemCelula + 0.5f;
            float extensao = TamanhoCelula - 2 * MargemCelula - 1;
            return new Rect(inicioX / TamanhoAtlas, inicioY / TamanhoAtlas, extensao / TamanhoAtlas, extensao / TamanhoAtlas);
        }

        internal static string Absoluto(string caminho) => Path.GetFullPath(Path.Combine(Application.dataPath, "..", caminho));
        internal static string RaizPacotes => Path.GetFullPath(Path.Combine(Application.dataPath, "../../Arte/Fontes/Pacotes"));
        internal static string CaminhoTextura(Paleta paleta) => PastaModelos + "/" + paleta.Pacote + "/Textures/" + paleta.Textura + ".png";
        internal static string CaminhoMaterialOriginal(Paleta paleta, bool personagem) => PastaMateriais +
            (personagem ? "/Personagens/" : "/ExcecoesUV/") + paleta.Textura + ".mat";

        internal static Paleta ObterPaleta(PacoteKayKit pacote, Material material)
        {
            string nome = material == null ? "" : material.name;
            string textura = material != null && material.mainTexture != null ? material.mainTexture.name : "";
            if (pacote == PacoteKayKit.RPGTools && nome.Equals("glass", StringComparison.OrdinalIgnoreCase))
                return Paletas[5];
            foreach (Paleta paleta in Paletas)
                if (paleta.Pacote == pacote && (nome.Equals(paleta.MaterialOriginal, StringComparison.OrdinalIgnoreCase)
                    || textura.Equals(paleta.Textura, StringComparison.OrdinalIgnoreCase))) return paleta;
            // Os sete pacotes de props têm uma paleta principal; extras exigem identificação inequívoca.
            if (pacote == PacoteKayKit.Adventurers || pacote == PacoteKayKit.RPGTools)
                throw new InvalidOperationException("Material KayKit desconhecido em " + pacote + ": " + nome + " / " + textura);
            return Paletas.First(p => p.Pacote == pacote);
        }

        public static bool EhPersonagem(string caminho)
        {
            string nome = Path.GetFileNameWithoutExtension(caminho);
            return (caminho.Contains("/Skeletons/") && new[] { "Skeleton_Warrior", "Skeleton_Rogue", "Skeleton_Minion", "Skeleton_Mage" }.Contains(nome))
                || (caminho.Contains("/Adventurers/") && new[] { "Knight", "Barbarian", "Mage", "Ranger", "Rogue", "Rogue_Hooded" }.Contains(nome));
        }

        internal static bool TentarPacote(string caminho, out PacoteKayKit pacote)
        {
            pacote = default;
            if (!caminho.StartsWith(PastaModelos + "/", StringComparison.Ordinal)) return false;
            string resto = caminho.Substring(PastaModelos.Length + 1);
            int barra = resto.IndexOf('/');
            return barra > 0 && Enum.TryParse(resto.Substring(0, barra), out pacote);
        }

        private static string EncontrarPasta(string raiz, string final)
        {
            string[] pastas = Directory.GetDirectories(raiz, "*", SearchOption.AllDirectories)
                .Where(p => p.Replace('\\', '/').EndsWith(final, StringComparison.OrdinalIgnoreCase)).OrderBy(p => p, StringComparer.Ordinal).ToArray();
            if (pastas.Length != 1) throw new IOException("Esperava uma pasta " + final + " em " + raiz + "; encontrei " + pastas.Length);
            return pastas[0];
        }

        public static string MotivoExclusao(PacoteKayKit pacote, string relativo)
        {
            string caminho = relativo.Replace('\\', '/').ToLowerInvariant();
            string nome = Path.GetFileNameWithoutExtension(caminho);
            if (pacote == PacoteKayKit.MedievalHexagon)
            {
                if (caminho.StartsWith("tiles/")) return "ladrilho hexagonal fora do terreno do jogo";
                if (Regex.IsMatch(caminho, @"(^|/)(green|red|yellow)/")) return "variante de cor duplicada; adotada blue";
                // Variantes de cor na mesma pasta (ex.: decoration/props/flag_green): idem, fica só a azul.
                if (Regex.IsMatch(nome, "_(green|red|yellow)$")) return "variante de cor duplicada; adotada blue";
            }
            if (pacote == PacoteKayKit.HalloweenBits && (nome.StartsWith("pumpkin_") || nome.StartsWith("tree_pine_orange_")
                || nome.StartsWith("tree_pine_yellow_") || nome.StartsWith("path_") || nome == "floor_dirt" || nome == "floor_dirt_small"))
                return "tema/piso excluído pelo contrato do Bloco A";
            if (pacote == PacoteKayKit.Adventurers && (nome.StartsWith("spellbook_") || nome.StartsWith("staff")
                || nome.StartsWith("wand") || nome == "smokebomb")) return "magia fora do tema do jogo";
            return null;
        }

        [MenuItem("Jogo/KayKit/Garantir pacotes importados")]
        public static void GarantirImportados()
        {
            if (importando) return;
            importando = true;
            try
            {
                var arquivos = new SortedDictionary<string, string>(StringComparer.Ordinal);
                var excluidos = new List<string>();
                foreach (PacoteKayKit pacote in Enum.GetValues(typeof(PacoteKayKit)))
                {
                    string raiz = Path.Combine(RaizPacotes, PastasOrigem[(int)pacote]);
                    if (!Directory.Exists(raiz)) throw new DirectoryNotFoundException("Pacote não extraído: " + raiz);
                    string origem = EncontrarPasta(raiz, "/assets/fbx(unity)");
                    foreach (string arquivo in Directory.GetFiles(origem, "*.fbx", SearchOption.AllDirectories).OrderBy(p => p, StringComparer.Ordinal))
                    {
                        string relativo = arquivo.Substring(origem.Length + 1);
                        string motivo = MotivoExclusao(pacote, relativo);
                        if (motivo != null) { excluidos.Add($"| {pacote} | {Path.GetFileNameWithoutExtension(arquivo)} | fora | {motivo} |"); continue; }
                        string nome = Path.GetFileNameWithoutExtension(arquivo);
                        if (pacote == PacoteKayKit.MedievalHexagon) nome = Regex.Replace(nome, "_(blue|green|red|yellow)$", "");
                        arquivos.Add(CaminhoFbx(pacote, nome), arquivo);
                    }
                    if (pacote == PacoteKayKit.Skeletons || pacote == PacoteKayKit.Adventurers)
                    {
                        string personagens = EncontrarPasta(raiz, "/characters/fbx");
                        foreach (string arquivo in Directory.GetFiles(personagens, "*.fbx"))
                            arquivos.Add(CaminhoFbx(pacote, Path.GetFileNameWithoutExtension(arquivo)), arquivo);
                    }
                    foreach (Paleta paleta in Paletas.Where(p => p.Pacote == pacote))
                    {
                        string textura = Directory.GetFiles(origem, paleta.Textura + ".png", SearchOption.AllDirectories)
                            .OrderBy(p => p, StringComparer.Ordinal).FirstOrDefault()
                            ?? throw new FileNotFoundException("Paleta original ausente: " + paleta.Textura);
                        CopiarSeDiferente(textura, CaminhoTextura(paleta));
                    }
                }
                string origemAnimacoes = EncontrarPasta(Path.Combine(RaizPacotes, "kaykit_character-animations"), "/animations/fbx/Rig_Medium");
                foreach (string arquivo in Directory.GetFiles(origemAnimacoes, "*.fbx"))
                    arquivos.Add(PastaModelos + "/Animacoes/Rig_Medium/" + Path.GetFileName(arquivo), arquivo);

                // Texturas e materiais existem ANTES do primeiro callback dos modelos.
                AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
                foreach (Paleta paleta in Paletas) ConfigurarTextura(CaminhoTextura(paleta), false);
                GerarAtlas();
                AtualizarMateriais();
                foreach (Paleta paleta in Paletas)
                {
                    Texture2D original = AssetDatabase.LoadAssetAtPath<Texture2D>(CaminhoTextura(paleta));
                    CriarMaterial(CaminhoMaterialOriginal(paleta, false), original, Color.white, new Color(.7f, .68f, .65f), Color.white);
                    if (paleta.Pacote == PacoteKayKit.Skeletons || paleta.Pacote == PacoteKayKit.Adventurers)
                        CriarMaterial(CaminhoMaterialOriginal(paleta, true), original, Color.white, new Color(.7f, .68f, .65f), Color.white);
                }
                AssetDatabase.SaveAssets();
                foreach (var par in arquivos)
                {
                    bool mudou = CopiarSeDiferente(par.Value, par.Key);
                    var importador = AssetImporter.GetAtPath(par.Key) as ModelImporter;
                    if (mudou || importador == null || importador.userData != Versao)
                        AssetDatabase.ImportAsset(par.Key, ImportAssetOptions.ForceSynchronousImport | ImportAssetOptions.ForceUpdate);
                }
                // Atualiza também as pedras antigas, sem copiar/extrair novos assets Quaternius.
                if (AssetDatabase.IsValidFolder(ImportarPacotesCC0.PastaQuaterniusNature))
                    foreach (string guid in AssetDatabase.FindAssets("t:Model", new[] { ImportarPacotesCC0.PastaQuaterniusNature }))
                    {
                        string caminho = AssetDatabase.GUIDToAssetPath(guid);
                        var importador = AssetImporter.GetAtPath(caminho) as ModelImporter;
                        if (PosProcessadorKayKit.EhOrganico(caminho) && importador != null && importador.userData != Versao)
                            AssetDatabase.ImportAsset(caminho, ImportAssetOptions.ForceSynchronousImport | ImportAssetOptions.ForceUpdate);
                    }
                string logs = Absoluto("Logs");
                Directory.CreateDirectory(logs);
                File.WriteAllLines(Path.Combine(logs, "kaykit-excluidos.txt"), excluidos, new UTF8Encoding(false));
                File.WriteAllLines(Path.Combine(logs, "kaykit-importados.txt"), arquivos.Keys.Select(p =>
                    $"| {p.Substring(PastaModelos.Length + 1).Split('/')[0]} | {Path.GetFileNameWithoutExtension(p)} | definir | importado; atribuir destino no catálogo |"), new UTF8Encoding(false));
                AssetDatabase.SaveAssets();
                Debug.Log($"[ImportarPacotesKayKit] {arquivos.Count} FBX conferidos; atlas fixo 2048; exclusões e inventário em Logs/kaykit-*.txt. Remonte os prefabs e combinados antigos.");
            }
            finally { importando = false; }
        }

        internal static bool CopiarSeDiferente(string origem, string destino)
        {
            byte[] bytes = File.ReadAllBytes(origem);
            string absoluto = Absoluto(destino);
            if (File.Exists(absoluto) && File.ReadAllBytes(absoluto).SequenceEqual(bytes)) return false;
            Directory.CreateDirectory(Path.GetDirectoryName(absoluto));
            File.WriteAllBytes(absoluto, bytes);
            return true;
        }

        private static void GerarAtlas()
        {
            // A assinatura inclui os bytes, evitando regenerar/reimportar 2048² a cada montador.
            string assinatura;
            using (var sha = SHA256.Create())
            using (var memoria = new MemoryStream())
            {
                byte[] versao = Encoding.UTF8.GetBytes(Versao);
                memoria.Write(versao, 0, versao.Length);
                foreach (Paleta paleta in Paletas)
                {
                    byte[] bytes = File.ReadAllBytes(Absoluto(CaminhoTextura(paleta)));
                    memoria.Write(bytes, 0, bytes.Length);
                }
                assinatura = Convert.ToBase64String(sha.ComputeHash(memoria.ToArray()));
            }
            var importador = AssetImporter.GetAtPath(CaminhoAtlas) as TextureImporter;
            if (importador != null && importador.userData == assinatura) return;
            var atlas = new Texture2D(TamanhoAtlas, TamanhoAtlas, TextureFormat.RGBA32, false);
            try
            {
                var pixels = new Color32[TamanhoAtlas * TamanhoAtlas];
                for (int i = 0; i < pixels.Length; i++) pixels[i] = new Color32(255, 255, 255, 255);
                int lado = TamanhoCelula - MargemCelula * 2;
                foreach (Paleta paleta in Paletas)
                {
                    var origem = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                    try
                    {
                        if (!origem.LoadImage(File.ReadAllBytes(Absoluto(CaminhoTextura(paleta)))))
                            throw new IOException("PNG inválido: " + paleta.Textura);
                        origem.wrapMode = TextureWrapMode.Clamp;
                        int x0 = paleta.Celula % 4 * TamanhoCelula + MargemCelula;
                        int y0 = paleta.Celula / 4 * TamanhoCelula + MargemCelula;
                        for (int y = 0; y < lado; y++)
                            for (int x = 0; x < lado; x++)
                                pixels[(y0 + y) * TamanhoAtlas + x0 + x] = origem.GetPixelBilinear((x + .5f) / lado, (y + .5f) / lado);
                    }
                    finally { UnityEngine.Object.DestroyImmediate(origem); }
                }
                atlas.SetPixels32(pixels);
                atlas.Apply(false);
                Directory.CreateDirectory(Absoluto(PastaMateriais));
                File.WriteAllBytes(Absoluto(CaminhoAtlas), atlas.EncodeToPNG());
            }
            finally { UnityEngine.Object.DestroyImmediate(atlas); }
            AssetDatabase.ImportAsset(CaminhoAtlas, ImportAssetOptions.ForceSynchronousImport | ImportAssetOptions.ForceUpdate);
            ConfigurarTextura(CaminhoAtlas, true);
            importador = (TextureImporter)AssetImporter.GetAtPath(CaminhoAtlas);
            importador.userData = assinatura;
            importador.SaveAndReimport();
        }

        private static void ConfigurarTextura(string caminho, bool atlas)
        {
            var importador = (TextureImporter)AssetImporter.GetAtPath(caminho);
            string marca = Versao + (atlas ? "/atlas" : "/original");
            if (!atlas && importador.userData == marca) return;
            importador.textureType = TextureImporterType.Default;
            importador.sRGBTexture = true;
            importador.isReadable = false;
            importador.mipmapEnabled = false;
            importador.wrapMode = atlas ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
            importador.filterMode = FilterMode.Bilinear;
            importador.maxTextureSize = TamanhoAtlas;
            importador.textureCompression = TextureImporterCompression.Uncompressed;
            var android = importador.GetPlatformTextureSettings("Android");
            android.name = "Android";
            android.overridden = true;
            android.maxTextureSize = TamanhoAtlas;
            android.format = TextureImporterFormat.ASTC_4x4;
            importador.SetPlatformTextureSettings(android);
            if (!atlas) importador.userData = marca;
            importador.SaveAndReimport();
        }

        private static void AtualizarMateriais()
        {
            Texture2D atlas = AssetDatabase.LoadAssetAtPath<Texture2D>(CaminhoAtlas);
            string[] props = { ImportarPacotesCC0.CaminhoMatKayKitSavana, ImportarPacotesCC0.CaminhoMatKayKitCaverna,
                ImportarPacotesCC0.CaminhoMatKayKitPirata, ImportarPacotesCC0.CaminhoMatKayKitVulcao };
            string[] rochas = { ImportarPacotesCC0.CaminhoMatRochaSavana, ImportarPacotesCC0.CaminhoMatRochaCaverna,
                ImportarPacotesCC0.CaminhoMatRochaPirata, ImportarPacotesCC0.CaminhoMatRochaVulcao };
            // A8-05: a textura das pedras já é escura (sRGB 0,41–0,54 medido no Blender); 0,55 por cima virava quase preto.
            // Caverna: textura × tom ≈ sRGB (0,46; 0,53; 0,54), ardósia média levemente azul-esverdeada.
            Color[] tons = { new Color(.86f, .51f, .34f), new Color(1.04f, 1.10f, 1.08f), new Color(1f, .95f, .83f), new Color(.36f, .32f, .30f) };
            Color[] sombras = { new Color(.74f, .63f, .56f), new Color(.66f, .65f, .63f), new Color(.73f, .70f, .63f), new Color(.70f, .59f, .53f) };
            Color[] bordas = { new Color(1f, .90f, .73f), new Color(.83f, .81f, .76f), new Color(1f, .96f, .84f), new Color(1f, .61f, .32f) };
            for (int i = 0; i < props.Length; i++)
            {
                CriarMaterial(props[i], atlas, Color.white, sombras[i], bordas[i]);
                CriarMaterial(rochas[i], atlas, tons[i], sombras[i], bordas[i]);
            }
            CriarMaterial(CaminhoMatItens, atlas, Color.white, new Color(.70f, .68f, .65f), new Color(.96f, .93f, .87f));
        }

        private static Material CriarMaterial(string caminho, Texture2D textura, Color cor, Color sombra, Color borda)
        {
            Shader shader = Shader.Find("Jogo/Toon") ?? throw new InvalidOperationException("Shader Jogo/Toon ausente.");
            Material mat = ImportarPacotesCC0.ObterOuCriarMaterialKayKitBioma(caminho,
                Path.GetFileNameWithoutExtension(caminho), shader, textura, cor, sombra, .08f, .10f, borda, .22f, 3.2f);
            mat.SetTextureScale("_BaseMap", Vector2.one);
            mat.SetTextureOffset("_BaseMap", Vector2.zero);
            mat.SetFloat("_UsarNormal", 0);
            mat.SetFloat("_UsarOndulacao", 0);
            mat.DisableKeyword("_NORMALMAP");
            mat.DisableKeyword("_ONDULAR");
            return mat;
        }

        /// <summary>Preserva os materiais próprios de personagens e exceções UV ao aplicar um bioma.</summary>
        public static void AplicarMaterial(GameObject objeto, Material material)
        {
            foreach (Renderer renderer in objeto.GetComponentsInChildren<Renderer>(true))
            {
                Material[] materiais = renderer.sharedMaterials;
                for (int i = 0; i < materiais.Length; i++)
                    if (materiais[i] == null || AssetDatabase.GetAssetPath(materiais[i].GetTexture("_BaseMap")) == CaminhoAtlas)
                        materiais[i] = material;
                renderer.sharedMaterials = materiais;
            }
        }

        public static string[] ObterModelosSemUso()
        {
            var raizes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (EditorBuildSettingsScene cena in EditorBuildSettings.scenes)
                if (cena.enabled && File.Exists(Absoluto(cena.path))) raizes.Add(cena.path);
            string[] todos = AssetDatabase.GetAllAssetPaths();
            foreach (string caminho in todos)
            {
                if (!caminho.StartsWith("Assets/", StringComparison.Ordinal) || AssetDatabase.IsValidFolder(caminho)) continue;
                bool prefab = caminho.EndsWith(".prefab", StringComparison.OrdinalIgnoreCase);
                bool raizAsset = caminho.Contains("/Resources/") || caminho.Contains("/Prefabs/")
                    || (caminho.Contains("/Modelos/") && caminho.Contains("/Combinados/"));
                // Um FBX jamais conta como prova de uso de si mesmo.
                if (prefab || (raizAsset && !caminho.EndsWith(".fbx", StringComparison.OrdinalIgnoreCase))) raizes.Add(caminho);
            }
            var usados = new HashSet<string>(AssetDatabase.GetDependencies(raizes.ToArray(), true), StringComparer.OrdinalIgnoreCase);
            return todos.Where(p => p.EndsWith(".fbx", StringComparison.OrdinalIgnoreCase)
                && (p.StartsWith(PastaModelos + "/", StringComparison.Ordinal) || p.StartsWith("Assets/_Projeto/Modelos/Kenney/", StringComparison.Ordinal)
                    || p.StartsWith("Assets/_Projeto/Modelos/Quaternius/", StringComparison.Ordinal)) && !usados.Contains(p))
                .OrderBy(p => p, StringComparer.Ordinal).ToArray();
        }

        [MenuItem("Jogo/KayKit/Listar modelos sem uso")]
        public static void ListarModelosSemUso()
        {
            string caminho = Absoluto("Logs/modelos-sem-uso.txt");
            Directory.CreateDirectory(Path.GetDirectoryName(caminho));
            string[] modelos = ObterModelosSemUso();
            File.WriteAllLines(caminho, modelos, new UTF8Encoding(false));
            Debug.Log($"[ImportarPacotesKayKit] {modelos.Length} FBX sem dependentes: {caminho}");
        }

        public static string[] ObterModelosSemDestino(string catalogo)
        {
            if (!File.Exists(catalogo)) throw new FileNotFoundException("Catálogo ausente: " + catalogo + ". O Claude deve registrar cada modelo como usado, reservado ou fora.", catalogo);
            var destinos = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string linha in File.ReadAllLines(catalogo))
            {
                string[] colunas = linha.Split('|');
                if (colunas.Length < 6) continue;
                string estado = colunas[3].Trim().Trim('`', '*').Trim();
                // "usado" também vale: os montadores assam cópias das malhas (MalhaAssada/Combinados), então o FBX
                // pode ficar sem dependentes mesmo em uso; o catálogo diz onde (coluna 4 obrigatória).
                if (estado != "reservado" && estado != "fora" && estado != "usado") continue;
                if (string.IsNullOrWhiteSpace(colunas[4])) continue;
                destinos.Add(NormalizarPacote(colunas[1]) + "/" + colunas[2].Trim().Trim('`').Replace(".fbx", ""));
            }
            return ObterModelosSemUso().Where(p =>
            {
                string[] partes = p.Substring("Assets/_Projeto/Modelos/".Length).Split('/');
                string pacote = partes[0] == "KayKit" ? partes[1] : partes[0] + "-" + partes[1];
                return !destinos.Contains(NormalizarPacote(pacote) + "/" + Path.GetFileNameWithoutExtension(p));
            }).ToArray();
        }

        private static string NormalizarPacote(string pacote)
        {
            string nome = Regex.Replace(pacote.ToLowerInvariant(), "[^a-z0-9]", "");
            nome = nome.Replace("kaykit", "");
            if (nome == "dungeonpack") return "dungeon";
            if (nome == "forestnaturepack") return "forestnature";
            if (nome == "medievalhexagonpack") return "medievalhexagon";
            if (nome == "rpgtoolsbits") return "rpgtools";
            if (nome == "fantasyweaponsbits") return "fantasyweapons";
            if (nome == "characteranimations" || nome == "animacoesrigmedium") return "animacoes";
            if (nome == "quaterniusultimatestylizednature") return "quaterniusnature";
            return nome;
        }
    }
}

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Jogo.Ferramentas;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Jogo.Testes
{
    public class ImportacaoKayKitTestes
    {
        private static string[] Modelos(string pasta) => AssetDatabase.FindAssets("t:Model", new[] { pasta })
            .Select(AssetDatabase.GUIDToAssetPath).Where(p => p.EndsWith(".fbx", StringComparison.OrdinalIgnoreCase)).ToArray();

        [TestCase(PacoteKayKit.ForestNature, 105)]
        [TestCase(PacoteKayKit.MedievalHexagon, 104)] // 107 menos as bandeiras verde, vermelha e amarela (fica a azul)
        [TestCase(PacoteKayKit.FantasyWeapons, 31)]
        [TestCase(PacoteKayKit.RPGTools, 49)]
        [TestCase(PacoteKayKit.Skeletons, 17)]
        [TestCase(PacoteKayKit.HalloweenBits, 45)]
        [TestCase(PacoteKayKit.Adventurers, 32)]
        public void PacoteImportadoPorInteiroSemOsExcluidos(PacoteKayKit pacote, int quantidade)
        {
            string pasta = ImportarPacotesKayKit.PastaModelos + "/" + pacote;
            Assert.That(AssetDatabase.IsValidFolder(pasta), Is.True, "Rode ImportarPacotesKayKit.GarantirImportados: " + pasta);
            string[] modelos = Modelos(pasta);
            Assert.That(modelos.Length, Is.EqualTo(quantidade), "Quantidade do pacote gratuito, após exclusões do contrato: " + pacote);
            foreach (string caminho in modelos)
            {
                Assert.That(AssetDatabase.LoadAssetAtPath<GameObject>(caminho), Is.Not.Null, caminho);
                Assert.That(ImportarPacotesKayKit.MotivoExclusao(pacote, Path.GetFileName(caminho)), Is.Null, caminho);
                Assert.That(caminho, Does.Not.Contain("/Resources/"));
            }
        }

        [Test]
        public void MateriaisDoContratoUsamAtlasOriginalEToon()
        {
            string[] caminhos = { ImportarPacotesCC0.CaminhoMatKayKitSavana, ImportarPacotesCC0.CaminhoMatKayKitCaverna,
                ImportarPacotesCC0.CaminhoMatKayKitPirata, ImportarPacotesCC0.CaminhoMatKayKitVulcao,
                ImportarPacotesCC0.CaminhoMatRochaSavana, ImportarPacotesCC0.CaminhoMatRochaCaverna,
                ImportarPacotesCC0.CaminhoMatRochaPirata, ImportarPacotesCC0.CaminhoMatRochaVulcao, ImportarPacotesKayKit.CaminhoMatItens };
            foreach (string caminho in caminhos)
            {
                Material mat = AssetDatabase.LoadAssetAtPath<Material>(caminho);
                Assert.That(mat, Is.Not.Null, caminho);
                Assert.That(mat.shader.name, Is.EqualTo("Jogo/Toon"), caminho);
                Assert.That(AssetDatabase.GetAssetPath(mat.GetTexture("_BaseMap")), Is.EqualTo(ImportarPacotesKayKit.CaminhoAtlas), caminho);
                if (Path.GetFileName(caminho).StartsWith("KayKit_")) Assert.That(mat.GetColor("_BaseColor"), Is.EqualTo(Color.white), caminho);
            }
            var atlas = AssetImporter.GetAtPath(ImportarPacotesKayKit.CaminhoAtlas) as TextureImporter;
            Assert.That(atlas, Is.Not.Null);
            Assert.That(atlas.mipmapEnabled, Is.False, "Mipmaps cruzariam as paletas.");
            Assert.That(atlas.maxTextureSize, Is.LessThanOrEqualTo(2048));
            var android = atlas.GetPlatformTextureSettings("Android");
            Assert.That(android.overridden, Is.True);
            Assert.That(android.format, Is.EqualTo(TextureImporterFormat.ASTC_4x4));
        }

        [Test]
        public void NenhumMaterialUsaPaletaDesbotada()
        {
            foreach (string guid in AssetDatabase.FindAssets("t:Material", new[] { "Assets/_Projeto" }))
            {
                string caminho = AssetDatabase.GUIDToAssetPath(guid);
                foreach (Material mat in AssetDatabase.LoadAllAssetsAtPath(caminho).OfType<Material>())
                    foreach (string propriedade in mat.GetTexturePropertyNames())
                    {
                        string textura = AssetDatabase.GetAssetPath(mat.GetTexture(propriedade));
                        foreach (string bioma in new[] { "savana", "caverna", "pirata", "vulcao" })
                            Assert.That(textura, Does.Not.EndWith("dungeon_texture_" + bioma + ".png"), caminho);
                    }
            }
        }

        [Test]
        public void AnimacoesRigMediumExistemSomenteUmaVez()
        {
            string[] modelos = Modelos(ImportarPacotesKayKit.PastaModelos);
            string[] animacoes = modelos.Where(p => Path.GetFileName(p).StartsWith("Rig_", StringComparison.Ordinal)).ToArray();
            string[] esperadas = { "CombatMelee", "CombatRanged", "General", "MovementAdvanced", "MovementBasic", "Simulation", "Special", "Tools" };
            Assert.That(animacoes.Length, Is.EqualTo(esperadas.Length));
            foreach (string nome in esperadas)
            {
                string caminho = ImportarPacotesKayKit.PastaModelos + "/Animacoes/Rig_Medium/Rig_Medium_" + nome + ".fbx";
                Assert.That(animacoes, Does.Contain(caminho));
                var importador = (ModelImporter)AssetImporter.GetAtPath(caminho);
                Assert.That(importador.animationType, Is.EqualTo(ModelImporterAnimationType.Generic));
                Assert.That(importador.importAnimation, Is.True);
                Assert.That(AssetDatabase.LoadAllAssetsAtPath(caminho).OfType<AnimationClip>().Any(c => !c.name.StartsWith("__preview__")), Is.True, caminho);
            }
            Assert.That(modelos.Any(p => p.Contains("Rig_Large")), Is.False);
        }

        [TestCase(PacoteKayKit.Skeletons, "Skeleton_Warrior", "skeleton_texture")]
        [TestCase(PacoteKayKit.Adventurers, "Rogue_Hooded", "rogue_texture")]
        public void PersonagensMantemRigLeveEMaterialProprio(PacoteKayKit pacote, string nome, string textura)
        {
            string caminho = ImportarPacotesKayKit.CaminhoFbx(pacote, nome);
            var importador = AssetImporter.GetAtPath(caminho) as ModelImporter;
            Assert.That(importador, Is.Not.Null, caminho);
            Assert.That(importador.animationType, Is.EqualTo(ModelImporterAnimationType.Generic));
            Assert.That(importador.skinWeights, Is.EqualTo(ModelImporterSkinWeights.Custom));
            Assert.That(importador.maxBonesPerVertex, Is.EqualTo(2));
            Assert.That(importador.optimizeGameObjects, Is.True);
            var modelo = ImportarPacotesKayKit.CarregarFbx(pacote, nome);
            Assert.That(modelo.GetComponentsInChildren<SkinnedMeshRenderer>(true).Length, Is.GreaterThan(0));
            foreach (Renderer renderer in modelo.GetComponentsInChildren<Renderer>(true))
                foreach (Material mat in renderer.sharedMaterials)
                {
                    Assert.That(AssetDatabase.GetAssetPath(mat), Does.Contain("/KayKit/Personagens/"));
                    Assert.That(mat.shader.name, Is.EqualTo("Jogo/Toon"));
                    Assert.That(mat.GetTexture("_BaseMap").name, Is.EqualTo(textura));
                }
        }

        [TestCase(PacoteKayKit.Dungeon, "barrel_large", 0)]
        [TestCase(PacoteKayKit.ResourceBits, "Gold_Bar", 1)]
        [TestCase(PacoteKayKit.ForestNature, "Rock_1_A_Color1", 2)]
        [TestCase(PacoteKayKit.MedievalHexagon, "building_mine", 3)]
        [TestCase(PacoteKayKit.HalloweenBits, "skull", 4)]
        [TestCase(PacoteKayKit.RPGTools, "shovel", 5)]
        [TestCase(PacoteKayKit.FantasyWeapons, "spear_A", 6)]
        [TestCase(PacoteKayKit.Adventurers, "mug_full", 10)]
        [TestCase(PacoteKayKit.Skeletons, "Skeleton_Blade", 15)]
        public void UvDaAmostraFicaNaCelulaFixa(PacoteKayKit pacote, string nome, int indice)
        {
            Rect celula = ImportarPacotesKayKit.RetanguloCelula(indice);
            ConferirUv(pacote, nome, ponto => Dentro(celula, ponto));
        }

        [Test]
        public void MapaPreservaAsDuasTexturasNaMesmaMalha()
        {
            Rect principal = ImportarPacotesKayKit.RetanguloCelula(5);
            Rect papel = ImportarPacotesKayKit.RetanguloCelula(8);
            bool viuPrincipal = false, viuPapel = false;
            ConferirUv(PacoteKayKit.RPGTools, "map", ponto =>
            {
                bool a = Dentro(principal, ponto), b = Dentro(papel, ponto);
                viuPrincipal |= a; viuPapel |= b;
                return a || b;
            });
            Assert.That(viuPrincipal && viuPapel, Is.True, "O mapa precisa da paleta e do desenho do papel.");
        }

        [TestCase("blueprint")]
        [TestCase("blueprint_stacked")]
        public void BlueprintComUvRepetidoPreservaMaterialOriginal(string nome)
        {
            var modelo = ImportarPacotesKayKit.CarregarFbx(PacoteKayKit.RPGTools, nome);
            var materiais = modelo.GetComponentsInChildren<Renderer>(true).SelectMany(r => r.sharedMaterials).ToArray();
            Assert.That(materiais.Any(m => AssetDatabase.GetAssetPath(m).Contains("/ExcecoesUV/")), Is.True,
                "UV original chega a 1,01595: não esmagar nem recortar o blueprint no atlas.");
        }

        [TestCase(PacoteKayKit.ForestNature, "Rock_1_A_Color1", true)]
        [TestCase(PacoteKayKit.Dungeon, "rubble_large", true)]
        [TestCase(PacoteKayKit.Dungeon, "barrel_large", false)]
        public void NormaisOrganicasSuavesECantosManufaturadosPreservados(PacoteKayKit pacote, string nome, bool organico)
        {
            var importador = (ModelImporter)AssetImporter.GetAtPath(ImportarPacotesKayKit.CaminhoFbx(pacote, nome));
            Assert.That(importador, Is.Not.Null);
            Assert.That(importador.importNormals, Is.EqualTo(organico ? ModelImporterNormals.Calculate : ModelImporterNormals.Import));
            if (organico) Assert.That(importador.normalSmoothingAngle, Is.EqualTo(50f));
        }

        private static bool Dentro(Rect celula, Vector2 ponto)
        {
            const float toleranciaCompressao = .0005f;
            return ponto.x >= celula.xMin - toleranciaCompressao && ponto.x <= celula.xMax + toleranciaCompressao
                && ponto.y >= celula.yMin - toleranciaCompressao && ponto.y <= celula.yMax + toleranciaCompressao;
        }

        private static void ConferirUv(PacoteKayKit pacote, string nome, Func<Vector2, bool> conferir)
        {
            // Leitura temporária igual à usada pelos montadores; restaurada mesmo se o teste falhar.
            string caminho = ImportarPacotesKayKit.CaminhoFbx(pacote, nome);
            var importador = AssetImporter.GetAtPath(caminho) as ModelImporter;
            Assert.That(importador, Is.Not.Null, "Rode GarantirImportados: " + caminho);
            bool legivel = importador.isReadable;
            try
            {
                if (!legivel) { importador.isReadable = true; importador.SaveAndReimport(); }
                GameObject modelo = ImportarPacotesKayKit.CarregarFbx(pacote, nome);
                var malhas = modelo.GetComponentsInChildren<MeshFilter>(true);
                Assert.That(malhas.Length, Is.GreaterThan(0), caminho);
                int vertices = 0;
                foreach (MeshFilter filtro in malhas)
                {
                    Vector2[] uv = filtro.sharedMesh.uv;
                    Assert.That(uv.Length, Is.EqualTo(filtro.sharedMesh.vertexCount), caminho);
                    foreach (Vector2 ponto in uv) Assert.That(conferir(ponto), Is.True, caminho + " UV " + ponto);
                    vertices += uv.Length;
                }
                Assert.That(vertices, Is.GreaterThan(0));
            }
            finally
            {
                if (importador.isReadable != legivel) { importador.isReadable = legivel; importador.SaveAndReimport(); }
            }
        }
    }
}

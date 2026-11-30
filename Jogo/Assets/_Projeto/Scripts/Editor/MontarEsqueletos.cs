using System;
using System.Collections.Generic;
using System.IO;
using Jogo.Inimigos.Piratas;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace Jogo.Ferramentas
{
    /// <summary>
    /// FIX-01 — Monta os 4 prefabs de esqueletos piratas (KayKit Skeletons + Character Animations)
    /// e o AnimatorController único para a invasão e o chefe da V2-04.
    /// Só visual e animação: sem IA, sem dano e sem alterar nenhuma cena.
    ///
    /// Uso pelo terminal (batchmode):
    ///   ferramentas\rodar-no-unity.ps1 -Metodo Jogo.Ferramentas.MontarEsqueletos.Montar
    /// </summary>
    public static class MontarEsqueletos
    {
        private const string Marca = "[MontarEsqueletos]";
        private const string Raiz = "Assets/_Projeto";

        public const string PastaPrefabs = Raiz + "/Resources/Piratas/Esqueletos";
        public const string PastaAnimacoes = Raiz + "/Animacoes";
        public const string CaminhoControlador = PastaAnimacoes + "/Esqueleto.controller";
        public const string CaminhoMaterialSkeletons = Raiz + "/Materiais/KayKit/Personagens/skeleton_texture.mat";
        public const string PastaAnimacoesRigMedium = ImportarPacotesKayKit.PastaModelos + "/Animacoes/Rig_Medium";

        public const string CaminhoMinion = PastaPrefabs + "/Esqueleto_Minion.prefab";
        public const string CaminhoRogue = PastaPrefabs + "/Esqueleto_Rogue.prefab";
        public const string CaminhoWarrior = PastaPrefabs + "/Esqueleto_Warrior.prefab";
        public const string CaminhoChefe = PastaPrefabs + "/Chefe.prefab";

        public const float EscalaChefe = 1.25f;
        public const int LimiteTriangulos = 4000;

        public const string ParametroVelocidade = "velocidade";
        public const string ParametroAtacar = "atacar";
        public const string ParametroFerido = "ferido";
        public const string ParametroSurgir = "surgir";
        public const string ParametroMorrer = "morrer";

        public static readonly string[] CaminhosPrefabs =
        {
            CaminhoMinion,
            CaminhoRogue,
            CaminhoWarrior,
            CaminhoChefe,
        };

        public static readonly string[] EstadosObrigatorios =
        {
            "Parado",
            "Andar",
            "Correr",
            "Atacar",
            "Ferido",
            "Morrer",
            "Surgir",
        };

        public static readonly string[] NomesOssoMaoDireita =
        {
            "handslot.r",
            "handslot_r",
            "hand.r",
            "hand_r",
            "wrist.r",
        };

        public static readonly string[] NomesOssoMaoEsquerda =
        {
            "handslot.l",
            "handslot_l",
            "hand.l",
            "hand_l",
            "wrist.l",
        };

        private sealed class EspecificacaoEsqueleto
        {
            public readonly string NomePrefab;
            public readonly string CaminhoPrefab;
            public readonly string ModeloPersonagem;
            public readonly float Escala;
            public readonly PacoteKayKit PacoteArma;
            public readonly string ModeloArma;
            public readonly (PacoteKayKit pacote, string modelo)[] DetalhesCapitao;

            public EspecificacaoEsqueleto(
                string nomePrefab,
                string caminhoPrefab,
                string modeloPersonagem,
                float escala,
                PacoteKayKit pacoteArma,
                string modeloArma,
                params (PacoteKayKit pacote, string modelo)[] detalhesCapitao)
            {
                NomePrefab = nomePrefab;
                CaminhoPrefab = caminhoPrefab;
                ModeloPersonagem = modeloPersonagem;
                Escala = escala;
                PacoteArma = pacoteArma;
                ModeloArma = modeloArma;
                DetalhesCapitao = detalhesCapitao;
            }
        }

        private sealed class EspecificacaoEstado
        {
            public readonly string NomeEstado;
            public readonly bool Loop;
            public readonly Vector3 PosicaoNoGrafo;
            public readonly (string fbx, string clipe)[] CandidatosExatos;
            public readonly string[] PalavrasFallback;
            public readonly string[] PalavrasIgnorarFallback;

            public EspecificacaoEstado(
                string nomeEstado,
                bool loop,
                Vector3 posicaoNoGrafo,
                (string fbx, string clipe)[] candidatosExatos,
                string[] palavrasFallback,
                string[] palavrasIgnorarFallback)
            {
                NomeEstado = nomeEstado;
                Loop = loop;
                PosicaoNoGrafo = posicaoNoGrafo;
                CandidatosExatos = candidatosExatos;
                PalavrasFallback = palavrasFallback;
                PalavrasIgnorarFallback = palavrasIgnorarFallback;
            }
        }

        private static readonly EspecificacaoEsqueleto[] Especificacoes =
        {
            new EspecificacaoEsqueleto(
                "Esqueleto_Minion",
                CaminhoMinion,
                "Skeleton_Minion",
                1f,
                PacoteKayKit.FantasyWeapons,
                "dagger_A"),
            new EspecificacaoEsqueleto(
                "Esqueleto_Rogue",
                CaminhoRogue,
                "Skeleton_Rogue",
                1f,
                PacoteKayKit.Skeletons,
                "Skeleton_Crossbow"),
            new EspecificacaoEsqueleto(
                "Esqueleto_Warrior",
                CaminhoWarrior,
                "Skeleton_Warrior",
                1f,
                PacoteKayKit.Skeletons,
                "Skeleton_Blade"),
            new EspecificacaoEsqueleto(
                "Chefe",
                CaminhoChefe,
                "Skeleton_Warrior",
                EscalaChefe,
                PacoteKayKit.FantasyWeapons,
                "halberd",
                (PacoteKayKit.Skeletons, "Skeleton_Shield_Large_A"),
                (PacoteKayKit.Skeletons, "Skeleton_Shield_Small_A"),
                (PacoteKayKit.MedievalHexagon, "flag")),
        };

        private static readonly EspecificacaoEstado[] EspecificacoesEstados =
        {
            new EspecificacaoEstado(
                "Parado",
                loop: true,
                new Vector3(240f, 40f, 0f),
                new[]
                {
                    ("Rig_Medium_Special", "Skeletons_Idle"),
                    ("Rig_Medium_General", "Idle_A"),
                    ("Rig_Medium_General", "Idle_B"),
                },
                new[] { "idle" },
                new[] { "lie", "sit", "combat", "crouch" }),
            new EspecificacaoEstado(
                "Andar",
                loop: true,
                new Vector3(500f, 40f, 0f),
                new[]
                {
                    ("Rig_Medium_Special", "Skeletons_Walking"),
                    ("Rig_Medium_MovementBasic", "Walking_A"),
                    ("Rig_Medium_MovementBasic", "Walking_B"),
                    ("Rig_Medium_MovementBasic", "Walking_C"),
                },
                new[] { "walking" },
                new[] { "backwards", "strafe" }),
            new EspecificacaoEstado(
                "Correr",
                loop: true,
                new Vector3(500f, 130f, 0f),
                new[]
                {
                    ("Rig_Medium_MovementBasic", "Running_A"),
                    ("Rig_Medium_MovementBasic", "Running_B"),
                },
                new[] { "running" },
                new[] { "strafe", "holding" }),
            new EspecificacaoEstado(
                "Atacar",
                loop: false,
                new Vector3(240f, 160f, 0f),
                new[]
                {
                    ("Rig_Medium_CombatMelee", "Melee_1H_Attack_Chop"),
                    ("Rig_Medium_CombatMelee", "Melee_1H_Attack_Slice_Diagonal"),
                    ("Rig_Medium_CombatMelee", "Melee_1H_Attack_Slice_Horizontal"),
                    ("Rig_Medium_CombatMelee", "Melee_1H_Attack_Stab"),
                },
                new[] { "attack" },
                new[] { "block" }),
            new EspecificacaoEstado(
                "Ferido",
                loop: false,
                new Vector3(240f, 240f, 0f),
                new[]
                {
                    ("Rig_Medium_General", "Hit_A"),
                    ("Rig_Medium_General", "Hit_B"),
                },
                new[] { "hit" },
                new[] { "block" }),
            new EspecificacaoEstado(
                "Morrer",
                loop: false,
                new Vector3(240f, 320f, 0f),
                new[]
                {
                    ("Rig_Medium_General", "Death_A"),
                    ("Rig_Medium_General", "Death_B"),
                    ("Rig_Medium_Special", "Skeletons_Death_Resurrect"),
                },
                new[] { "death" },
                new string[0]),
            new EspecificacaoEstado(
                "Surgir",
                loop: false,
                new Vector3(240f, 400f, 0f),
                new[]
                {
                    ("Rig_Medium_Special", "Skeletons_Spawn_Ground"),
                    ("Rig_Medium_Special", "Skeletons_Awaken_Floor"),
                    ("Rig_Medium_Special", "Skeletons_Awaken_Standing"),
                    ("Rig_Medium_General", "Spawn_Ground"),
                    ("Rig_Medium_General", "Spawn_Air"),
                },
                new[] { "spawn", "awaken" },
                new string[0]),
        };

        private static readonly string[] ArquivosAnimacaoConhecidos =
        {
            "Rig_Medium_Special",
            "Rig_Medium_General",
            "Rig_Medium_MovementBasic",
            "Rig_Medium_CombatMelee",
            "Rig_Medium_CombatRanged",
            "Rig_Medium_MovementAdvanced",
        };

        // Ordem de prioridade ao podar acessórios opcionais caso o personagem passe do limite de triângulos.
        private static readonly string[] PalavrasAcessoriosRemoviveis =
        {
            "cloak", "cape", "quiver", "hood", "hat", "helmet", "pauldron",
            "armor", "shield", "bag", "pouch", "belt", "mask", "bandana",
            "scarf", "collar", "sheath", "strap", "horn", "crown", "feather",
            "jaw", "eyes", "eye", "teeth", "tooth",
        };

        private static readonly string[] PalavrasCorpoEssencial =
        {
            "body", "head", "skull", "arm", "leg", "torso", "rib", "pelvis", "spine", "hand", "foot",
        };

        [MenuItem("Jogo/Montar esqueletos", priority = 56)]
        public static void Montar()
        {
            if (Application.isPlaying)
                throw new InvalidOperationException($"{Marca} Saia do modo Play antes de montar os esqueletos.");

            GarantirPasta(PastaPrefabs);
            GarantirPasta(PastaAnimacoes);

            Material matSkeletons = ValidarMaterialExistente(CaminhoMaterialSkeletons, "paleta de Skeletons");
            Material matItens = ValidarMaterialExistente(ImportarPacotesKayKit.CaminhoMatItens, "atlas de itens KayKit");

            var clipesPorEstado = ResolverClipesDeAnimacao();
            AnimatorController controlador = GarantirControlador(clipesPorEstado);

            var resumo = new List<string>(Especificacoes.Length);
            var personagensPreparados = new HashSet<string>(StringComparer.Ordinal);

            for (int i = 0; i < Especificacoes.Length; i++)
            {
                EspecificacaoEsqueleto esp = Especificacoes[i];
                string caminhoPersonagem = ImportarPacotesKayKit.CaminhoFbx(PacoteKayKit.Skeletons, esp.ModeloPersonagem);
                if (personagensPreparados.Add(caminhoPersonagem))
                    GarantirPersonagemImportadoComOssos(caminhoPersonagem);

                int triangulos = MontarPrefab(esp, caminhoPersonagem, matSkeletons, matItens, controlador, out string detalheLog);
                resumo.Add($"{esp.NomePrefab}={triangulos} tri ({detalheLog})");
            }

            AssetDatabase.SaveAssets();
            Debug.Log($"{Marca} 4 prefabs prontos em {PastaPrefabs} (controller: {CaminhoControlador}; meta <= {LimiteTriangulos} tri): "
                + string.Join(" | ", resumo));
        }

        // ---------- Validação de materiais ----------

        private static Material ValidarMaterialExistente(string caminho, string descricao)
        {
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(caminho);
            if (mat == null)
                throw new FileNotFoundException(
                    $"{Marca} Material ausente ({descricao}): {caminho}. Rode ImportarPacotesKayKit.GarantirImportados antes.",
                    caminho);
            if (mat.shader == null || mat.shader.name != "Jogo/Toon")
                throw new InvalidOperationException($"{Marca} Material {caminho} deveria usar o shader Jogo/Toon.");
            if (mat.GetTexture("_BaseMap") == null)
                throw new InvalidOperationException($"{Marca} Material {caminho} está sem _BaseMap.");
            if (!mat.enableInstancing)
                throw new InvalidOperationException($"{Marca} Material {caminho} está com GPU Instancing desligado.");
            return mat;
        }

        // ---------- Personagens e ossos expostos ----------

        private static void GarantirPersonagemImportadoComOssos(string caminhoFbx)
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(caminhoFbx) == null)
                throw new FileNotFoundException(
                    $"{Marca} FBX de esqueleto ausente: {caminhoFbx}. Rode ImportarPacotesKayKit.GarantirImportados.",
                    caminhoFbx);

            var importador = AssetImporter.GetAtPath(caminhoFbx) as ModelImporter
                ?? throw new InvalidOperationException($"{Marca} AssetImporter inválido em {caminhoFbx}.");

            if (importador.avatarSetup == ModelImporterAvatarSetup.NoAvatar)
            {
                importador.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                importador.SaveAndReimport();
                importador = AssetImporter.GetAtPath(caminhoFbx) as ModelImporter;
            }

            string[] todosCaminhos = importador.transformPaths ?? Array.Empty<string>();
            string maoDireita = EncontrarCaminhoOsso(todosCaminhos, NomesOssoMaoDireita);
            string maoEsquerda = EncontrarCaminhoOsso(todosCaminhos, NomesOssoMaoEsquerda);

            if (string.IsNullOrEmpty(maoDireita))
            {
                throw new InvalidOperationException(
                    $"{Marca} Osso da mão direita (handslot.r) não encontrado em {caminhoFbx}. "
                    + $"Caminhos no FBX ({todosCaminhos.Length}): {string.Join(", ", todosCaminhos)}");
            }

            var desejados = new List<string>(2) { maoDireita };
            if (!string.IsNullOrEmpty(maoEsquerda)) desejados.Add(maoEsquerda);

            string[] atuais = importador.extraExposedTransformPaths ?? Array.Empty<string>();
            var lista = new List<string>(atuais.Length + desejados.Count);
            var conjunto = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < atuais.Length; i++)
            {
                if (!string.IsNullOrEmpty(atuais[i]) && conjunto.Add(atuais[i]))
                    lista.Add(atuais[i]);
            }

            bool alterou = false;
            for (int i = 0; i < desejados.Count; i++)
            {
                if (conjunto.Add(desejados[i]))
                {
                    lista.Add(desejados[i]);
                    alterou = true;
                }
            }

            if (alterou)
            {
                importador.extraExposedTransformPaths = lista.ToArray();
                importador.SaveAndReimport();
            }
        }

        private static string EncontrarCaminhoOsso(string[] caminhos, string[] nomesCandidatos)
        {
            if (caminhos == null || caminhos.Length == 0) return null;
            for (int c = 0; c < nomesCandidatos.Length; c++)
            {
                string alvo = nomesCandidatos[c];
                for (int i = 0; i < caminhos.Length; i++)
                {
                    string folha = UltimoSegmento(caminhos[i]);
                    if (folha.Equals(alvo, StringComparison.OrdinalIgnoreCase))
                        return caminhos[i];
                }
            }
            return null;
        }

        private static string UltimoSegmento(string caminho)
        {
            if (string.IsNullOrEmpty(caminho)) return string.Empty;
            int barra = caminho.LastIndexOf('/');
            return barra >= 0 ? caminho.Substring(barra + 1) : caminho;
        }

        // ---------- Animações e AnimatorController ----------

        private static Dictionary<string, AnimationClip> ResolverClipesDeAnimacao()
        {
            var clipesPorFbx = new Dictionary<string, List<AnimationClip>>(StringComparer.OrdinalIgnoreCase);
            var arquivosDisponiveis = new List<string>();

            for (int i = 0; i < ArquivosAnimacaoConhecidos.Length; i++)
            {
                string nomeFbx = ArquivosAnimacaoConhecidos[i];
                string caminho = PastaAnimacoesRigMedium + "/" + nomeFbx + ".fbx";
                if (AssetDatabase.LoadAssetAtPath<GameObject>(caminho) == null) continue;
                arquivosDisponiveis.Add(nomeFbx);
                clipesPorFbx[nomeFbx] = CarregarClipesDoFbx(caminho);
            }

            if (arquivosDisponiveis.Count == 0)
            {
                throw new FileNotFoundException(
                    $"{Marca} Nenhum FBX de animação Rig_Medium encontrado em {PastaAnimacoesRigMedium}. "
                    + "Rode ImportarPacotesKayKit.GarantirImportados.",
                    PastaAnimacoesRigMedium);
            }

            // 1. Descobre o melhor clipe para cada estado e registra se precisa loop.
            var escolhas = new Dictionary<string, (string fbx, string nomeBruto, bool loop, bool usouFallback)>(StringComparer.Ordinal);
            var loopPorFbx = new Dictionary<string, Dictionary<string, bool>>(StringComparer.OrdinalIgnoreCase);

            for (int e = 0; e < EspecificacoesEstados.Length; e++)
            {
                EspecificacaoEstado esp = EspecificacoesEstados[e];
                if (!TentarEscolherClipe(esp, clipesPorFbx, out string fbxEscolhido, out AnimationClip clipeEscolhido, out bool usouFallback))
                {
                    var todos = new List<string>();
                    foreach (var par in clipesPorFbx)
                        for (int k = 0; k < par.Value.Count; k++)
                            todos.Add($"{par.Key}:{par.Value[k].name}");
                    throw new InvalidOperationException(
                        $"{Marca} Clipe ausente para o estado '{esp.NomeEstado}'. "
                        + $"Clipes encontrados em {PastaAnimacoesRigMedium}: {string.Join(", ", todos)}");
                }

                escolhas[esp.NomeEstado] = (fbxEscolhido, clipeEscolhido.name, esp.Loop, usouFallback);
                if (!loopPorFbx.TryGetValue(fbxEscolhido, out Dictionary<string, bool> mapa))
                {
                    mapa = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
                    loopPorFbx[fbxEscolhido] = mapa;
                }
                mapa[clipeEscolhido.name] = esp.Loop;

                if (usouFallback)
                {
                    Debug.LogWarning(
                        $"{Marca} Estado '{esp.NomeEstado}': nome exato ausente; usado o clipe mais parecido '{clipeEscolhido.name}' de {fbxEscolhido}.fbx.");
                }
            }

            // 2. Garante loopTime correto nos FBX escolhidos (reimporta só quando necessário).
            foreach (var par in loopPorFbx)
            {
                string caminho = PastaAnimacoesRigMedium + "/" + par.Key + ".fbx";
                if (GarantirLoopNosClipesDoFbx(caminho, par.Value))
                    clipesPorFbx[par.Key] = CarregarClipesDoFbx(caminho);
            }

            // 3. Recarrega as referências definitivas dos AnimationClip pós-reimportação.
            var resultado = new Dictionary<string, AnimationClip>(EspecificacoesEstados.Length, StringComparer.Ordinal);
            var logClipes = new List<string>(EspecificacoesEstados.Length);
            for (int e = 0; e < EspecificacoesEstados.Length; e++)
            {
                string estado = EspecificacoesEstados[e].NomeEstado;
                var escolha = escolhas[estado];
                AnimationClip clipe = EncontrarClipePorNomeExato(clipesPorFbx[escolha.fbx], escolha.nomeBruto)
                    ?? throw new InvalidOperationException(
                        $"{Marca} Clipe '{escolha.nomeBruto}' desapareceu após reimportar {escolha.fbx}.fbx.");
                resultado[estado] = clipe;
                logClipes.Add($"{estado}={escolha.fbx}:{clipe.name}");
            }

            Debug.Log($"{Marca} Clipes ligados ao controller: {string.Join(", ", logClipes)}");
            return resultado;
        }

        private static List<AnimationClip> CarregarClipesDoFbx(string caminhoFbx)
        {
            var lista = new List<AnimationClip>();
            Object[] subAssets = AssetDatabase.LoadAllAssetsAtPath(caminhoFbx);
            for (int i = 0; i < subAssets.Length; i++)
            {
                if (subAssets[i] is AnimationClip clipe
                    && !clipe.name.StartsWith("__preview__", StringComparison.OrdinalIgnoreCase))
                {
                    lista.Add(clipe);
                }
            }
            return lista;
        }

        private static bool TentarEscolherClipe(
            EspecificacaoEstado esp,
            Dictionary<string, List<AnimationClip>> clipesPorFbx,
            out string fbxEscolhido,
            out AnimationClip clipeEscolhido,
            out bool usouFallback)
        {
            // Busca exata (preferindo o FBX indicado).
            for (int i = 0; i < esp.CandidatosExatos.Length; i++)
            {
                string fbx = esp.CandidatosExatos[i].fbx;
                string alvo = esp.CandidatosExatos[i].clipe;
                if (clipesPorFbx.TryGetValue(fbx, out List<AnimationClip> lista))
                {
                    AnimationClip achado = EncontrarClipePorNomeLimpo(lista, alvo);
                    if (achado != null)
                    {
                        fbxEscolhido = fbx;
                        clipeEscolhido = achado;
                        usouFallback = false;
                        return true;
                    }
                }
            }

            // Segunda passagem: nome exato em qualquer outro FBX Rig_Medium.
            for (int i = 0; i < esp.CandidatosExatos.Length; i++)
            {
                string alvo = esp.CandidatosExatos[i].clipe;
                foreach (var par in clipesPorFbx)
                {
                    AnimationClip achado = EncontrarClipePorNomeLimpo(par.Value, alvo);
                    if (achado != null)
                    {
                        fbxEscolhido = par.Key;
                        clipeEscolhido = achado;
                        usouFallback = false;
                        return true;
                    }
                }
            }

            // Fallback pelo nome mais parecido.
            for (int p = 0; p < esp.PalavrasFallback.Length; p++)
            {
                string palavra = esp.PalavrasFallback[p];
                foreach (var par in clipesPorFbx)
                {
                    for (int k = 0; k < par.Value.Count; k++)
                    {
                        AnimationClip candidato = par.Value[k];
                        string limpo = LimparNomeClipe(candidato.name).ToLowerInvariant();
                        if (!limpo.Contains(palavra)) continue;
                        if (ContemAlgumaPalavra(limpo, esp.PalavrasIgnorarFallback)) continue;
                        fbxEscolhido = par.Key;
                        clipeEscolhido = candidato;
                        usouFallback = true;
                        return true;
                    }
                }
            }

            fbxEscolhido = null;
            clipeEscolhido = null;
            usouFallback = false;
            return false;
        }

        private static AnimationClip EncontrarClipePorNomeLimpo(List<AnimationClip> lista, string alvo)
        {
            for (int i = 0; i < lista.Count; i++)
            {
                if (LimparNomeClipe(lista[i].name).Equals(alvo, StringComparison.OrdinalIgnoreCase))
                    return lista[i];
            }
            return null;
        }

        private static AnimationClip EncontrarClipePorNomeExato(List<AnimationClip> lista, string nomeBruto)
        {
            for (int i = 0; i < lista.Count; i++)
            {
                if (lista[i].name.Equals(nomeBruto, StringComparison.Ordinal))
                    return lista[i];
            }
            string limpo = LimparNomeClipe(nomeBruto);
            return EncontrarClipePorNomeLimpo(lista, limpo);
        }

        private static string LimparNomeClipe(string nome)
        {
            if (string.IsNullOrEmpty(nome)) return string.Empty;
            int barra = nome.LastIndexOf('|');
            return barra >= 0 ? nome.Substring(barra + 1) : nome;
        }

        private static bool GarantirLoopNosClipesDoFbx(string caminhoFbx, Dictionary<string, bool> loopsEsperados)
        {
            var importador = AssetImporter.GetAtPath(caminhoFbx) as ModelImporter;
            if (importador == null) return false;

            ModelImporterClipAnimation[] clipes = importador.clipAnimations;
            if (clipes == null || clipes.Length == 0)
                clipes = importador.defaultClipAnimations;
            if (clipes == null || clipes.Length == 0)
                return false;

            bool mudou = false;
            for (int i = 0; i < clipes.Length; i++)
            {
                if (!TentarObterLoopEsperado(loopsEsperados, clipes[i].name, out bool loop)) continue;
                if (clipes[i].loopTime != loop || (loop && !clipes[i].loopPose))
                {
                    clipes[i].loopTime = loop;
                    clipes[i].loopPose = loop;
                    mudou = true;
                }
            }

            if (!mudou) return false;
            importador.clipAnimations = clipes;
            importador.SaveAndReimport();
            return true;
        }

        private static bool TentarObterLoopEsperado(Dictionary<string, bool> mapa, string nome, out bool loop)
        {
            if (mapa.TryGetValue(nome, out loop)) return true;
            string limpo = LimparNomeClipe(nome);
            foreach (var par in mapa)
            {
                if (LimparNomeClipe(par.Key).Equals(limpo, StringComparison.OrdinalIgnoreCase))
                {
                    loop = par.Value;
                    return true;
                }
            }
            loop = false;
            return false;
        }

        private static AnimatorController GarantirControlador(Dictionary<string, AnimationClip> clipesPorEstado)
        {
            AnimatorController controlador = AssetDatabase.LoadAssetAtPath<AnimatorController>(CaminhoControlador);
            bool criadoAgora = false;

            if (controlador == null)
            {
                controlador = AnimatorController.CreateAnimatorControllerAtPath(CaminhoControlador);
                criadoAgora = true;
            }

            GarantirParametro(controlador, ParametroVelocidade, AnimatorControllerParameterType.Float);
            GarantirParametro(controlador, ParametroAtacar, AnimatorControllerParameterType.Trigger);
            GarantirParametro(controlador, ParametroFerido, AnimatorControllerParameterType.Trigger);
            GarantirParametro(controlador, ParametroSurgir, AnimatorControllerParameterType.Trigger);
            GarantirParametro(controlador, ParametroMorrer, AnimatorControllerParameterType.Trigger);

            AnimatorStateMachine maquina = controlador.layers[0].stateMachine;
            var estados = new Dictionary<string, AnimatorState>(EspecificacoesEstados.Length, StringComparer.Ordinal);

            for (int i = 0; i < EspecificacoesEstados.Length; i++)
            {
                EspecificacaoEstado esp = EspecificacoesEstados[i];
                AnimatorState estado = EncontrarOuCriarEstado(maquina, esp.NomeEstado, esp.PosicaoNoGrafo);
                if (criadoAgora || estado.motion == null)
                    estado.motion = clipesPorEstado[esp.NomeEstado];
                estados[esp.NomeEstado] = estado;
            }

            if (criadoAgora || maquina.defaultState == null)
                maquina.defaultState = estados["Parado"];

            if (criadoAgora)
            {
                // Transições de locomoção
                AdicionarTransicaoFloat(estados["Parado"], estados["Andar"], AnimatorConditionMode.Greater, 0.1f, 0.12f);
                AdicionarTransicaoFloat(estados["Andar"], estados["Parado"], AnimatorConditionMode.Less, 0.08f, 0.12f);
                AdicionarTransicaoFloat(estados["Andar"], estados["Correr"], AnimatorConditionMode.Greater, 0.6f, 0.12f);
                AdicionarTransicaoFloat(estados["Correr"], estados["Andar"], AnimatorConditionMode.Less, 0.55f, 0.12f);
                AdicionarTransicaoFloat(estados["Parado"], estados["Correr"], AnimatorConditionMode.Greater, 0.6f, 0.12f);
                AdicionarTransicaoFloat(estados["Correr"], estados["Parado"], AnimatorConditionMode.Less, 0.08f, 0.12f);

                // Transições por trigger
                AdicionarTransicaoAnyState(maquina, estados["Atacar"], ParametroAtacar, 0.08f, canTransitionToSelf: false);
                AdicionarTransicaoAnyState(maquina, estados["Ferido"], ParametroFerido, 0.05f, canTransitionToSelf: true);
                AdicionarTransicaoAnyState(maquina, estados["Surgir"], ParametroSurgir, 0.0f, canTransitionToSelf: true);
                AdicionarTransicaoAnyState(maquina, estados["Morrer"], ParametroMorrer, 0.08f, canTransitionToSelf: false);

                // Retorno automático ao estado Parado (Morrer permanece caído até Reiniciar)
                AdicionarRetornoComExitTime(estados["Atacar"], estados["Parado"]);
                AdicionarRetornoComExitTime(estados["Ferido"], estados["Parado"]);
                AdicionarRetornoComExitTime(estados["Surgir"], estados["Parado"]);
            }

            EditorUtility.SetDirty(controlador);
            return controlador;
        }

        private static void GarantirParametro(AnimatorController controlador, string nome, AnimatorControllerParameterType tipo)
        {
            AnimatorControllerParameter[] parametros = controlador.parameters;
            for (int i = 0; i < parametros.Length; i++)
            {
                if (parametros[i].name == nome && parametros[i].type == tipo)
                    return;
            }
            controlador.AddParameter(nome, tipo);
        }

        private static AnimatorState EncontrarOuCriarEstado(AnimatorStateMachine maquina, string nome, Vector3 posicao)
        {
            ChildAnimatorState[] existentes = maquina.states;
            for (int i = 0; i < existentes.Length; i++)
            {
                if (existentes[i].state != null && existentes[i].state.name == nome)
                    return existentes[i].state;
            }
            return maquina.AddState(nome, posicao);
        }

        private static void AdicionarTransicaoFloat(
            AnimatorState origem,
            AnimatorState destino,
            AnimatorConditionMode modo,
            float limiar,
            float duracao)
        {
            AnimatorStateTransition t = origem.AddTransition(destino);
            t.hasExitTime = false;
            t.duration = duracao;
            t.AddCondition(modo, limiar, ParametroVelocidade);
        }

        private static void AdicionarTransicaoAnyState(
            AnimatorStateMachine maquina,
            AnimatorState destino,
            string trigger,
            float duracao,
            bool canTransitionToSelf)
        {
            AnimatorStateTransition t = maquina.AddAnyStateTransition(destino);
            t.hasExitTime = false;
            t.duration = duracao;
            t.canTransitionToSelf = canTransitionToSelf;
            t.AddCondition(AnimatorConditionMode.If, 0f, trigger);
        }

        private static void AdicionarRetornoComExitTime(AnimatorState origem, AnimatorState destino)
        {
            AnimatorStateTransition t = origem.AddTransition(destino);
            t.hasExitTime = true;
            t.exitTime = 0.9f;
            t.duration = 0.1f;
        }

        // ---------- Montagem de cada prefab ----------

        private static int MontarPrefab(
            EspecificacaoEsqueleto esp,
            string caminhoPersonagem,
            Material matSkeletons,
            Material matItens,
            AnimatorController controlador,
            out string detalheLog)
        {
            GameObject fbxPersonagem = AssetDatabase.LoadAssetAtPath<GameObject>(caminhoPersonagem)
                ?? throw new FileNotFoundException($"{Marca} FBX ausente: {caminhoPersonagem}", caminhoPersonagem);
            Avatar avatar = CarregarSubAsset<Avatar>(caminhoPersonagem)
                ?? throw new InvalidOperationException($"{Marca} Avatar ausente em {caminhoPersonagem}.");

            GameObject fbxArma = CarregarFbxObrigatorio(esp.PacoteArma, esp.ModeloArma);

            var raiz = new GameObject(esp.NomePrefab);
            try
            {
                GameObject modelo = Object.Instantiate(fbxPersonagem, raiz.transform, false);
                modelo.name = "Modelo";
                modelo.transform.localPosition = Vector3.zero;
                modelo.transform.localRotation = Quaternion.identity;
                modelo.transform.localScale = Vector3.one * esp.Escala;

                RemoverColisoresECloth(modelo);
                AplicarMateriaisESkinningCorpo(modelo, matSkeletons);

                // Mede a altura real antes de expandir localBounds para frustum culling (evita levantar o personagem no ar).
                Bounds limitesReais = MedirLimitesAtivos(modelo);
                if (limitesReais.size.y > 0.05f && Mathf.Abs(limitesReais.min.y) > 0.02f)
                {
                    modelo.transform.localPosition = new Vector3(0f, -limitesReais.min.y, 0f);
                }

                ExpandirLimitesSkinned(modelo);

                Transform ossoMaoDireita = EncontrarOssoNaHierarquia(modelo.transform, NomesOssoMaoDireita)
                    ?? throw new InvalidOperationException(
                        $"{Marca} Osso da mão direita (handslot.r) não apareceu na hierarquia de {esp.ModeloPersonagem}. "
                        + "Verifique extraExposedTransformPaths no importador do FBX.");

                GameObject arma = AnexarEquipamento(fbxArma, ossoMaoDireita, "Arma_" + esp.ModeloArma, matItens);
                int triArma = ContarTriangulosAtivos(arma);

                string detalheEscolhidoNome = "nenhum";
                int triDetalhe = 0;
                GameObject detalheInstancia = null;

                if (esp.DetalhesCapitao != null && esp.DetalhesCapitao.Length > 0)
                {
                    Transform ossoMaoEsquerda = EncontrarOssoNaHierarquia(modelo.transform, NomesOssoMaoEsquerda)
                        ?? throw new InvalidOperationException(
                            $"{Marca} Osso da mão esquerda (handslot.l) não apareceu na hierarquia de {esp.ModeloPersonagem}.");

                    // Tenta primeiro o detalhe principal (escudo grande); se existir fallback mais leve e precisar, troca abaixo.
                    int triCorpoPotencial = ContarTriangulosCorpoSemAcessorios(modelo, arma, null);
                    for (int d = 0; d < esp.DetalhesCapitao.Length; d++)
                    {
                        var opcao = esp.DetalhesCapitao[d];
                        string caminhoDetalhe = ImportarPacotesKayKit.CaminhoFbx(opcao.pacote, opcao.modelo);
                        GameObject fbxDetalhe = AssetDatabase.LoadAssetAtPath<GameObject>(caminhoDetalhe);
                        if (fbxDetalhe == null) continue;

                        if (detalheInstancia != null) Object.DestroyImmediate(detalheInstancia);
                        detalheInstancia = AnexarEquipamento(fbxDetalhe, ossoMaoEsquerda, "Detalhe_" + opcao.modelo, matItens);
                        detalheEscolhidoNome = opcao.modelo;
                        triDetalhe = ContarTriangulosAtivos(detalheInstancia);

                        if (triCorpoPotencial + triArma + triDetalhe <= LimiteTriangulos || d == esp.DetalhesCapitao.Length - 1)
                            break;
                    }

                    if (detalheInstancia == null)
                    {
                        throw new FileNotFoundException(
                            $"{Marca} Nenhum modelo de detalhe de capitão encontrado para {esp.NomePrefab}.");
                    }
                }

                // Poda acessórios opcionais somente se o total passar do limite de triângulos.
                var removidos = PodarAcessoriosSeNecessario(modelo, arma, detalheInstancia, LimiteTriangulos);

                // Garante Animator no nó do FBX para que os caminhos dos ossos batam com o Avatar.
                if (!modelo.TryGetComponent(out Animator animador))
                    animador = modelo.AddComponent<Animator>();
                animador.runtimeAnimatorController = controlador;
                animador.avatar = avatar;
                animador.applyRootMotion = false;
                animador.cullingMode = AnimatorCullingMode.CullCompletely;
                animador.updateMode = AnimatorUpdateMode.Normal;

                // Componente de API visual na raiz.
                if (!raiz.TryGetComponent(out EsqueletoVisual visual))
                    visual = raiz.AddComponent<EsqueletoVisual>();
                visual.ConfigurarAnimador(animador);

                // Um CapsuleCollider por personagem, ajustado ao porte real (sem a folga do culling).
                ConfigurarCapsuleCollider(raiz, limitesReais, esp.Escala);

                // Limpa flags Static e garante camada Default (0) e zero MeshCollider/Cloth.
                LimparHierarquiaFinal(raiz);

                int totalTriangulos = ContarTriangulosAtivos(raiz);
                int triCorpo = totalTriangulos - triArma - triDetalhe;

                if (totalTriangulos > LimiteTriangulos)
                {
                    Debug.LogWarning(
                        $"{Marca} {esp.NomePrefab} ficou com {totalTriangulos} triângulos (acima da meta de {LimiteTriangulos}). "
                        + $"Malhas restantes: {DescreverMalhas(raiz)}");
                }

                GameObject salvo = PrefabUtility.SaveAsPrefabAsset(raiz, esp.CaminhoPrefab, out bool ok);
                if (!ok || salvo == null)
                    throw new InvalidOperationException($"{Marca} Falha ao salvar prefab em {esp.CaminhoPrefab}.");

                string notaRemovidos = removidos.Count > 0 ? $", podados: {string.Join("+", removidos)}" : "";
                detalheLog = $"corpo {triCorpo} + {esp.ModeloArma} {triArma}"
                    + (triDetalhe > 0 ? $" + {detalheEscolhidoNome} {triDetalhe}" : "")
                    + notaRemovidos;
                return totalTriangulos;
            }
            finally
            {
                Object.DestroyImmediate(raiz);
            }
        }

        private static GameObject CarregarFbxObrigatorio(PacoteKayKit pacote, string modelo)
        {
            string caminho = ImportarPacotesKayKit.CaminhoFbx(pacote, modelo);
            return AssetDatabase.LoadAssetAtPath<GameObject>(caminho)
                ?? throw new FileNotFoundException(
                    $"{Marca} FBX de arma/acessório ausente: {caminho}. Rode ImportarPacotesKayKit.GarantirImportados.",
                    caminho);
        }

        private static void AplicarMateriaisESkinningCorpo(GameObject modelo, Material matSkeletons)
        {
            foreach (Renderer renderer in modelo.GetComponentsInChildren<Renderer>(true))
            {
                if (!(renderer is SkinnedMeshRenderer) && !(renderer is MeshRenderer)) continue;

                Mesh malha = renderer is SkinnedMeshRenderer pele
                    ? pele.sharedMesh
                    : (renderer.TryGetComponent(out MeshFilter filtro) ? filtro.sharedMesh : null);
                int subMalhas = malha != null && malha.subMeshCount > 0 ? malha.subMeshCount : 1;
                var materiais = new Material[subMalhas];
                for (int i = 0; i < subMalhas; i++) materiais[i] = matSkeletons;
                renderer.sharedMaterials = materiais;
                renderer.shadowCastingMode = ShadowCastingMode.On;
                renderer.receiveShadows = true;

                if (renderer is SkinnedMeshRenderer smr)
                {
                    smr.quality = SkinQuality.Bone2;
                    smr.updateWhenOffscreen = false;
                }
            }
        }

        private static void ExpandirLimitesSkinned(GameObject modelo)
        {
            foreach (SkinnedMeshRenderer smr in modelo.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                AjustarLimitesSkinned(smr);
        }

        private static void AjustarLimitesSkinned(SkinnedMeshRenderer smr)
        {
            Bounds limites = smr.localBounds;
            if (limites.size.sqrMagnitude < 0.001f && smr.sharedMesh != null)
                limites = smr.sharedMesh.bounds;
            if (limites.size.sqrMagnitude < 0.001f)
                limites = new Bounds(new Vector3(0f, 1f, 0f), new Vector3(1.2f, 2f, 1.2f));
            else
                limites.Expand(0.25f);
            smr.localBounds = limites;
        }

        private static GameObject AnexarEquipamento(GameObject fbx, Transform osso, string nomeObjeto, Material matItens)
        {
            GameObject instancia = Object.Instantiate(fbx, osso, false);
            instancia.name = nomeObjeto;
            instancia.transform.localPosition = Vector3.zero;
            instancia.transform.localRotation = Quaternion.identity;
            instancia.transform.localScale = Vector3.one;

            foreach (Animator anim in instancia.GetComponentsInChildren<Animator>(true))
                Object.DestroyImmediate(anim);
            RemoverColisoresECloth(instancia);
            TrocarPeleSemOssos(instancia);

            ImportarPacotesKayKit.AplicarMaterial(instancia, matItens);
            foreach (Renderer renderer in instancia.GetComponentsInChildren<Renderer>(true))
            {
                renderer.shadowCastingMode = ShadowCastingMode.On;
                renderer.receiveShadows = true;
                if (renderer is SkinnedMeshRenderer smr)
                {
                    smr.quality = SkinQuality.Bone2;
                    smr.updateWhenOffscreen = false;
                    AjustarLimitesSkinned(smr);
                }
            }
            return instancia;
        }

        private static void TrocarPeleSemOssos(GameObject objeto)
        {
            foreach (SkinnedMeshRenderer pele in objeto.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (pele.bones != null && pele.bones.Length > 0) continue;
                GameObject dono = pele.gameObject;
                Mesh malha = pele.sharedMesh;
                Material[] materiais = pele.sharedMaterials;
                Object.DestroyImmediate(pele);
                if (!dono.TryGetComponent(out MeshFilter filtro)) filtro = dono.AddComponent<MeshFilter>();
                filtro.sharedMesh = malha;
                if (!dono.TryGetComponent(out MeshRenderer mr)) mr = dono.AddComponent<MeshRenderer>();
                mr.sharedMaterials = materiais;
            }
        }

        private static List<string> PodarAcessoriosSeNecessario(
            GameObject modelo,
            GameObject arma,
            GameObject detalhe,
            int limite)
        {
            var removidos = new List<string>();
            int total = ContarTriangulosAtivos(modelo);
            if (total <= limite) return removidos;

            var candidatos = new List<(Renderer renderer, int prioridade, int triangulos)>();
            foreach (Renderer r in modelo.GetComponentsInChildren<Renderer>(true))
            {
                if (arma != null && r.transform.IsChildOf(arma.transform)) continue;
                if (detalhe != null && r.transform.IsChildOf(detalhe.transform)) continue;
                if (!EhAcessorioRemovivel(r.name, out int prioridade)) continue;
                int tris = ContarTriangulosRenderer(r);
                if (tris <= 0) continue;
                candidatos.Add((r, prioridade, tris));
            }

            // Remove primeiro acessórios secundários (menor prioridade numérica) e, em empate, os mais pesados.
            candidatos.Sort((a, b) =>
            {
                int cmp = a.prioridade.CompareTo(b.prioridade);
                return cmp != 0 ? cmp : b.triangulos.CompareTo(a.triangulos);
            });

            for (int i = 0; i < candidatos.Count && total > limite; i++)
            {
                Renderer r = candidatos[i].renderer;
                if (r == null) continue;
                string nome = r.name;
                int tris = candidatos[i].triangulos;
                RemoverRendererComSeguranca(r);
                total -= tris;
                removidos.Add(nome);
            }

            return removidos;
        }

        private static int ContarTriangulosCorpoSemAcessorios(GameObject modelo, GameObject arma, GameObject detalhe)
        {
            int total = 0;
            foreach (Renderer r in modelo.GetComponentsInChildren<Renderer>(true))
            {
                if (arma != null && r.transform.IsChildOf(arma.transform)) continue;
                if (detalhe != null && r.transform.IsChildOf(detalhe.transform)) continue;
                if (EhAcessorioRemovivel(r.name, out _)) continue;
                total += ContarTriangulosRenderer(r);
            }
            return total;
        }

        private static bool EhAcessorioRemovivel(string nome, out int prioridade)
        {
            string baixo = nome.ToLowerInvariant();
            for (int i = 0; i < PalavrasAcessoriosRemoviveis.Length; i++)
            {
                if (baixo.Contains(PalavrasAcessoriosRemoviveis[i]))
                {
                    prioridade = i;
                    return true;
                }
            }
            if (!ContemAlgumaPalavra(baixo, PalavrasCorpoEssencial))
            {
                prioridade = PalavrasAcessoriosRemoviveis.Length;
                return true;
            }
            prioridade = int.MaxValue;
            return false;
        }

        private static void RemoverRendererComSeguranca(Renderer r)
        {
            GameObject go = r.gameObject;
            if (go.transform.childCount == 0)
            {
                Object.DestroyImmediate(go);
                return;
            }
            Object.DestroyImmediate(r);
            if (go.TryGetComponent(out MeshFilter filtro))
                Object.DestroyImmediate(filtro);
        }

        private static void ConfigurarCapsuleCollider(GameObject raiz, Bounds limites, float escala)
        {
            float alturaPadrao = 1.95f * escala;
            float raioPadrao = 0.36f * escala;

            float altura = limites.size.y > 0.2f
                ? Mathf.Clamp(limites.size.y, 1.4f * escala, 2.5f * escala)
                : alturaPadrao;
            float largura = Mathf.Max(limites.size.x, limites.size.z);
            float raio = largura > 0.2f
                ? Mathf.Clamp(largura * 0.28f, 0.28f * escala, 0.52f * escala)
                : raioPadrao;

            if (!raiz.TryGetComponent(out CapsuleCollider capsula))
                capsula = raiz.AddComponent<CapsuleCollider>();
            capsula.direction = 1;
            capsula.height = altura;
            capsula.radius = raio;
            capsula.center = new Vector3(0f, altura * 0.5f, 0f);
            capsula.isTrigger = false;
        }

        private static void RemoverColisoresECloth(GameObject objeto)
        {
            foreach (Cloth tecido in objeto.GetComponentsInChildren<Cloth>(true))
                Object.DestroyImmediate(tecido);
            foreach (Collider colisor in objeto.GetComponentsInChildren<Collider>(true))
                Object.DestroyImmediate(colisor);
        }

        private static void LimparHierarquiaFinal(GameObject raiz)
        {
            foreach (Transform t in raiz.GetComponentsInChildren<Transform>(true))
            {
                GameObject go = t.gameObject;
                go.isStatic = false;
                go.layer = 0;
                GameObjectUtility.SetStaticEditorFlags(go, 0);
                if (go.TryGetComponent(out MeshCollider meshCollider))
                    Object.DestroyImmediate(meshCollider);
                if (go.TryGetComponent(out Cloth tecido))
                    Object.DestroyImmediate(tecido);
            }
        }

        // ---------- Auxiliares públicos (reaproveitados pelos testes) ----------

        public static Transform EncontrarOssoNaHierarquia(Transform raiz, string[] nomesCandidatos)
        {
            if (raiz == null || nomesCandidatos == null) return null;
            Transform[] todos = raiz.GetComponentsInChildren<Transform>(true);
            for (int c = 0; c < nomesCandidatos.Length; c++)
            {
                string alvo = nomesCandidatos[c];
                for (int i = 0; i < todos.Length; i++)
                {
                    if (todos[i].name.Equals(alvo, StringComparison.OrdinalIgnoreCase))
                        return todos[i];
                }
            }
            return null;
        }

        public static int ContarTriangulosAtivos(GameObject raiz)
        {
            if (raiz == null) return 0;
            int total = 0;
            foreach (Renderer r in raiz.GetComponentsInChildren<Renderer>(true))
            {
                if (!r.enabled || !EstaAtivoNaHierarquia(r.transform, raiz.transform)) continue;
                total += ContarTriangulosRenderer(r);
            }
            return total;
        }

        public static int ContarTriangulosRenderer(Renderer renderer)
        {
            if (renderer == null) return 0;
            Mesh malha = renderer is SkinnedMeshRenderer pele
                ? pele.sharedMesh
                : (renderer.TryGetComponent(out MeshFilter filtro) ? filtro.sharedMesh : null);
            return ContarTriangulosMalha(malha);
        }

        public static int ContarTriangulosMalha(Mesh malha)
        {
            if (malha == null) return 0;
            int total = 0;
            int subMalhas = malha.subMeshCount;
            for (int i = 0; i < subMalhas; i++)
                total += (int)(malha.GetIndexCount(i) / 3u);
            return total;
        }

        public static bool EstaAtivoNaHierarquia(Transform alvo, Transform limiteRaiz)
        {
            Transform atual = alvo;
            while (atual != null)
            {
                if (!atual.gameObject.activeSelf) return false;
                if (atual == limiteRaiz) break;
                atual = atual.parent;
            }
            return true;
        }

        private static Bounds MedirLimitesAtivos(GameObject raiz)
        {
            bool tem = false;
            var limites = new Bounds();
            foreach (Renderer r in raiz.GetComponentsInChildren<Renderer>(true))
            {
                if (!r.enabled || !EstaAtivoNaHierarquia(r.transform, raiz.transform)) continue;
                if (!tem) { limites = r.bounds; tem = true; }
                else limites.Encapsulate(r.bounds);
            }
            return limites;
        }

        private static string DescreverMalhas(GameObject raiz)
        {
            var partes = new List<string>();
            foreach (Renderer r in raiz.GetComponentsInChildren<Renderer>(true))
            {
                if (!r.enabled || !EstaAtivoNaHierarquia(r.transform, raiz.transform)) continue;
                partes.Add($"{r.name}={ContarTriangulosRenderer(r)}");
            }
            return string.Join(", ", partes);
        }

        private static bool ContemAlgumaPalavra(string texto, string[] palavras)
        {
            if (palavras == null) return false;
            for (int i = 0; i < palavras.Length; i++)
            {
                if (texto.Contains(palavras[i])) return true;
            }
            return false;
        }

        private static T CarregarSubAsset<T>(string caminho) where T : Object
        {
            Object[] assets = AssetDatabase.LoadAllAssetsAtPath(caminho);
            for (int i = 0; i < assets.Length; i++)
            {
                if (assets[i] is T encontrado) return encontrado;
            }
            return null;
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

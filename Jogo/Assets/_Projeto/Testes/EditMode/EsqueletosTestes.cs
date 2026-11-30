using System;
using System.Collections.Generic;
using System.Reflection;
using Jogo.Ferramentas;
using Jogo.Inimigos.Piratas;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.Rendering;

namespace Jogo.Testes
{
    /// <summary>
    /// FIX-01: confere os 4 prefabs de esqueletos piratas e o AnimatorController único
    /// preparados para a invasão e o chefe da V2-04.
    /// </summary>
    public class EsqueletosTestes
    {
        private const string AvisoRodar = "rode MontarEsqueletos.Montar";

        [Test]
        public void QuatroPrefabsExistemComVisualAnimadorECapsula()
        {
            AnimatorController controlador = CarregarControladorOuFalhar();
            Transform modeloWarrior = null;
            Transform modeloChefe = null;

            for (int i = 0; i < MontarEsqueletos.CaminhosPrefabs.Length; i++)
            {
                string caminho = MontarEsqueletos.CaminhosPrefabs[i];
                GameObject prefab = CarregarPrefabOuFalhar(caminho);

                Assert.IsTrue(prefab.TryGetComponent(out EsqueletoVisual visual),
                    $"{prefab.name} está sem EsqueletoVisual ({AvisoRodar}).");

                Animator animador = prefab.GetComponentInChildren<Animator>(true);
                Assert.IsNotNull(animador, $"{prefab.name} está sem Animator ({AvisoRodar}).");
                Assert.AreSame(controlador, animador.runtimeAnimatorController,
                    $"{prefab.name} não usa o AnimatorController único {MontarEsqueletos.CaminhoControlador}.");
                Assert.AreSame(animador, visual.Animador,
                    $"{prefab.name} tem EsqueletoVisual sem referência ligada ao Animator.");
                Assert.IsFalse(animador.applyRootMotion, $"{prefab.name} deve ter applyRootMotion = false.");
                Assert.AreEqual(AnimatorCullingMode.CullCompletely, animador.cullingMode,
                    $"{prefab.name} deve ter cullingMode = CullCompletely.");
                Assert.IsNotNull(animador.avatar, $"{prefab.name} está sem Avatar no Animator.");

                CapsuleCollider[] capsulas = prefab.GetComponentsInChildren<CapsuleCollider>(true);
                Assert.AreEqual(1, capsulas.Length,
                    $"{prefab.name} deve ter exatamente 1 CapsuleCollider (encontrados: {capsulas.Length}).");

                if (caminho == MontarEsqueletos.CaminhoWarrior) modeloWarrior = animador.transform;
                if (caminho == MontarEsqueletos.CaminhoChefe) modeloChefe = animador.transform;
            }

            Assert.IsNotNull(modeloWarrior);
            Assert.IsNotNull(modeloChefe);
            float proporcao = modeloChefe.localScale.y / Mathf.Max(0.001f, modeloWarrior.localScale.y);
            Assert.AreEqual(MontarEsqueletos.EscalaChefe, proporcao, 0.02f,
                "Chefe deve ser 25% maior que o Esqueleto_Warrior.");
        }

        [Test]
        public void TodoSkinnedMeshRendererUsaBone2SemOffscreenSemClothENadaStatic()
        {
            for (int i = 0; i < MontarEsqueletos.CaminhosPrefabs.Length; i++)
            {
                GameObject prefab = CarregarPrefabOuFalhar(MontarEsqueletos.CaminhosPrefabs[i]);

                SkinnedMeshRenderer[] peles = prefab.GetComponentsInChildren<SkinnedMeshRenderer>(true);
                Assert.Greater(peles.Length, 0, $"{prefab.name} não tem nenhum SkinnedMeshRenderer.");

                for (int p = 0; p < peles.Length; p++)
                {
                    SkinnedMeshRenderer pele = peles[p];
                    Assert.AreEqual(SkinQuality.Bone2, pele.quality,
                        $"{prefab.name}/{pele.name} deve usar SkinQuality.Bone2.");
                    Assert.IsFalse(pele.updateWhenOffscreen,
                        $"{prefab.name}/{pele.name} deve ter updateWhenOffscreen = false.");
                    Assert.AreEqual(ShadowCastingMode.On, pele.shadowCastingMode,
                        $"{prefab.name}/{pele.name} deve projetar sombra.");
                    Assert.Greater(pele.localBounds.size.sqrMagnitude, 0.001f,
                        $"{prefab.name}/{pele.name} está com localBounds inválidos.");
                }

                Cloth[] tecidos = prefab.GetComponentsInChildren<Cloth>(true);
                Assert.IsEmpty(tecidos, $"{prefab.name} não pode conter componentes Cloth.");

                foreach (Transform t in prefab.GetComponentsInChildren<Transform>(true))
                {
                    Assert.IsFalse(t.gameObject.isStatic, $"{prefab.name}/{t.name} não pode ser Static.");
                    Assert.AreEqual((StaticEditorFlags)0, GameObjectUtility.GetStaticEditorFlags(t.gameObject),
                        $"{prefab.name}/{t.name} não pode ter StaticEditorFlags.");
                }
            }
        }

        [Test]
        public void MateriaisSaoJogoToonComBaseMapEInstancing()
        {
            for (int i = 0; i < MontarEsqueletos.CaminhosPrefabs.Length; i++)
            {
                GameObject prefab = CarregarPrefabOuFalhar(MontarEsqueletos.CaminhosPrefabs[i]);
                Renderer[] renderers = prefab.GetComponentsInChildren<Renderer>(true);
                Assert.Greater(renderers.Length, 0, $"{prefab.name} não possui renderers.");

                for (int r = 0; r < renderers.Length; r++)
                {
                    Renderer renderer = renderers[r];
                    if (!renderer.enabled || !MontarEsqueletos.EstaAtivoNaHierarquia(renderer.transform, prefab.transform))
                        continue;

                    Material[] materiais = renderer.sharedMaterials;
                    Assert.Greater(materiais.Length, 0, $"{prefab.name}/{renderer.name} está sem materiais.");

                    for (int m = 0; m < materiais.Length; m++)
                    {
                        Material mat = materiais[m];
                        Assert.IsNotNull(mat, $"{prefab.name}/{renderer.name} tem material nulo no índice {m}.");
                        Assert.IsNotNull(mat.shader, $"{prefab.name}/{renderer.name} tem material sem shader.");
                        Assert.AreEqual("Jogo/Toon", mat.shader.name,
                            $"{prefab.name}/{renderer.name} usa shader '{mat.shader.name}' em vez de Jogo/Toon.");
                        Assert.IsNotNull(mat.GetTexture("_BaseMap"),
                            $"{prefab.name}/{renderer.name} ({mat.name}) está sem _BaseMap.");
                        Assert.IsTrue(mat.enableInstancing,
                            $"{prefab.name}/{renderer.name} ({mat.name}) está com enableInstancing desligado.");
                    }
                }
            }
        }

        [Test]
        public void NenhumPrefabTemMeshCollider()
        {
            for (int i = 0; i < MontarEsqueletos.CaminhosPrefabs.Length; i++)
            {
                GameObject prefab = CarregarPrefabOuFalhar(MontarEsqueletos.CaminhosPrefabs[i]);
                MeshCollider[] colisoresMalha = prefab.GetComponentsInChildren<MeshCollider>(true);
                Assert.IsEmpty(colisoresMalha, $"{prefab.name} não pode conter MeshCollider.");
            }
        }

        [Test]
        public void ControladorTemSeteEstadosComClipeEParametrosEsperados()
        {
            AnimatorController controlador = CarregarControladorOuFalhar();

            Assert.Greater(controlador.layers.Length, 0, "AnimatorController sem camadas.");
            AnimatorStateMachine maquina = controlador.layers[0].stateMachine;
            Assert.IsNotNull(maquina, "AnimatorController sem máquina de estados.");

            var estados = new Dictionary<string, AnimatorState>(StringComparer.Ordinal);
            ChildAnimatorState[] filhos = maquina.states;
            for (int i = 0; i < filhos.Length; i++)
            {
                if (filhos[i].state != null)
                    estados[filhos[i].state.name] = filhos[i].state;
            }

            for (int i = 0; i < MontarEsqueletos.EstadosObrigatorios.Length; i++)
            {
                string nomeEstado = MontarEsqueletos.EstadosObrigatorios[i];
                Assert.IsTrue(estados.TryGetValue(nomeEstado, out AnimatorState estado),
                    $"Estado '{nomeEstado}' ausente em {MontarEsqueletos.CaminhoControlador} ({AvisoRodar}).");
                var clipe = estado.motion as AnimationClip;
                Assert.IsNotNull(clipe,
                    $"Estado '{nomeEstado}' em {MontarEsqueletos.CaminhoControlador} está sem AnimationClip.");
                Assert.IsFalse(clipe.name.StartsWith("__preview__", StringComparison.OrdinalIgnoreCase),
                    $"Estado '{nomeEstado}' usa clipe de prévia inválido.");
            }

            ConfirmarParametro(controlador, MontarEsqueletos.ParametroVelocidade, AnimatorControllerParameterType.Float);
            ConfirmarParametro(controlador, MontarEsqueletos.ParametroAtacar, AnimatorControllerParameterType.Trigger);
            ConfirmarParametro(controlador, MontarEsqueletos.ParametroFerido, AnimatorControllerParameterType.Trigger);
            ConfirmarParametro(controlador, MontarEsqueletos.ParametroSurgir, AnimatorControllerParameterType.Trigger);
            ConfirmarParametro(controlador, MontarEsqueletos.ParametroMorrer, AnimatorControllerParameterType.Trigger);
        }

        [Test]
        public void ArmaEstaPresaNoOssoDaMao()
        {
            for (int i = 0; i < MontarEsqueletos.CaminhosPrefabs.Length; i++)
            {
                string caminho = MontarEsqueletos.CaminhosPrefabs[i];
                GameObject prefab = CarregarPrefabOuFalhar(caminho);

                Transform ossoDireito = MontarEsqueletos.EncontrarOssoNaHierarquia(
                    prefab.transform, MontarEsqueletos.NomesOssoMaoDireita);
                Assert.IsNotNull(ossoDireito,
                    $"{prefab.name} não tem o osso da mão direita (handslot.r) exposto ({AvisoRodar}).");

                Renderer[] renderersArma = ossoDireito.GetComponentsInChildren<Renderer>(true);
                Assert.Greater(renderersArma.Length, 0,
                    $"{prefab.name} não tem nenhuma arma com malha presa em {ossoDireito.name}.");

                if (caminho == MontarEsqueletos.CaminhoChefe)
                {
                    Transform ossoEsquerdo = MontarEsqueletos.EncontrarOssoNaHierarquia(
                        prefab.transform, MontarEsqueletos.NomesOssoMaoEsquerda);
                    Assert.IsNotNull(ossoEsquerdo,
                        "Chefe não tem o osso da mão esquerda (handslot.l) exposto para o detalhe de capitão.");
                    Assert.Greater(ossoEsquerdo.GetComponentsInChildren<Renderer>(true).Length, 0,
                        "Chefe está sem detalhe de capitão (escudo/bandeira) preso na mão esquerda.");
                }
            }
        }

        [Test]
        public void InvasaoInteiraCabeNoOrcamentoDoPlano()
        {
            int maisPesado = 0, chefe = 0;
            for (int i = 0; i < MontarEsqueletos.CaminhosPrefabs.Length; i++)
            {
                GameObject prefab = CarregarPrefabOuFalhar(MontarEsqueletos.CaminhosPrefabs[i]);
                int triangulos = MontarEsqueletos.ContarTriangulosAtivos(prefab);
                TestContext.WriteLine($"{prefab.name}: {triangulos} triângulos (limite {MontarEsqueletos.LimiteTriangulos})");
                Assert.Greater(triangulos, 0, $"{prefab.name} não tem triângulos ativos.");
                Assert.LessOrEqual(triangulos, MontarEsqueletos.LimiteTriangulos,
                    $"{prefab.name} tem {triangulos} triângulos (acima do limite de {MontarEsqueletos.LimiteTriangulos}).");
                if (MontarEsqueletos.CaminhosPrefabs[i] == MontarEsqueletos.CaminhoChefe) chefe = triangulos;
                else maisPesado = Mathf.Max(maisPesado, triangulos);
            }
            int invasao = 4 * maisPesado + chefe; // pior caso: 4 do esqueleto mais pesado e o chefe
            TestContext.WriteLine($"invasão: 4 × {maisPesado} + chefe {chefe} = {invasao} (plano: ~30 mil; limite {MontarEsqueletos.LimiteInvasao})");
            Assert.LessOrEqual(invasao, MontarEsqueletos.LimiteInvasao);
        }

        [Test]
        public void TodoEsqueletoTemOlhosEMandibula()
        {
            for (int i = 0; i < MontarEsqueletos.CaminhosPrefabs.Length; i++)
            {
                GameObject prefab = CarregarPrefabOuFalhar(MontarEsqueletos.CaminhosPrefabs[i]);
                foreach (string parte in new[] { "Eyes", "Jaw" })
                {
                    bool achou = false;
                    foreach (Renderer desenho in prefab.GetComponentsInChildren<Renderer>(false))
                        achou |= desenho.enabled && desenho.name.EndsWith(parte, System.StringComparison.OrdinalIgnoreCase);
                    Assert.IsTrue(achou, prefab.name + " está sem " + parte);
                }
            }
        }

        [Test]
        public void EsqueletoVisualNaoTemUpdateEUsaHashesEstaticosCorretos()
        {
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
            Assert.IsNull(typeof(EsqueletoVisual).GetMethod("Update", flags),
                "EsqueletoVisual não pode implementar Update (custo zero por quadro).");
            Assert.IsNull(typeof(EsqueletoVisual).GetMethod("FixedUpdate", flags),
                "EsqueletoVisual não pode implementar FixedUpdate.");
            Assert.IsNull(typeof(EsqueletoVisual).GetMethod("LateUpdate", flags),
                "EsqueletoVisual não pode implementar LateUpdate.");

            Assert.AreEqual(Animator.StringToHash(MontarEsqueletos.ParametroVelocidade), EsqueletoVisual.HashVelocidade);
            Assert.AreEqual(Animator.StringToHash(MontarEsqueletos.ParametroAtacar), EsqueletoVisual.HashAtacar);
            Assert.AreEqual(Animator.StringToHash(MontarEsqueletos.ParametroFerido), EsqueletoVisual.HashFerido);
            Assert.AreEqual(Animator.StringToHash(MontarEsqueletos.ParametroSurgir), EsqueletoVisual.HashSurgir);
            Assert.AreEqual(Animator.StringToHash(MontarEsqueletos.ParametroMorrer), EsqueletoVisual.HashMorrer);
        }

        private static GameObject CarregarPrefabOuFalhar(string caminho)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(caminho);
            Assert.IsNotNull(prefab, $"Prefab ausente ({caminho}): {AvisoRodar}");
            return prefab;
        }

        private static AnimatorController CarregarControladorOuFalhar()
        {
            var controlador = AssetDatabase.LoadAssetAtPath<AnimatorController>(MontarEsqueletos.CaminhoControlador);
            Assert.IsNotNull(controlador, $"Controlador ausente ({MontarEsqueletos.CaminhoControlador}): {AvisoRodar}");
            return controlador;
        }

        private static void ConfirmarParametro(
            AnimatorController controlador,
            string nome,
            AnimatorControllerParameterType tipo)
        {
            AnimatorControllerParameter[] parametros = controlador.parameters;
            for (int i = 0; i < parametros.Length; i++)
            {
                if (parametros[i].name == nome && parametros[i].type == tipo)
                    return;
            }
            Assert.Fail($"Parâmetro '{nome}' ({tipo}) ausente em {MontarEsqueletos.CaminhoControlador} ({AvisoRodar}).");
        }
    }
}

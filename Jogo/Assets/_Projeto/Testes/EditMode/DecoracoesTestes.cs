using System;
using System.Collections.Generic;
using Jogo.Construcao;
using Jogo.Core;
using Jogo.Itens;
using Jogo.Qualidade;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Jogo.Testes
{
    public sealed class DecoracoesTestes
    {
        [Test]
        public void IdsUnicosComPrefixoESemColisaoComItensPecasEEstacoes()
        {
            IReadOnlyList<DecoracaoDefinicao> todas = BancoDecoracoes.Todas;
            Assert.That(todas, Is.Not.Null);
            Assert.That(todas.Count, Is.GreaterThan(0), "O catálogo de decorações não pode estar vazio.");

            var vistos = new HashSet<string>(StringComparer.Ordinal);
            var idsPecas = new HashSet<string>(StringComparer.Ordinal);
            List<PecaDefinicao> pecas = BancoPecas.Todas;
            for (int i = 0; i < pecas.Count; i++)
                if (pecas[i] != null && !string.IsNullOrEmpty(pecas[i].tipo)) idsPecas.Add(pecas[i].tipo);

            var idsEstacoes = new HashSet<string>(StringComparer.Ordinal);
            OpcaoConstrucao[] opcoes = ConstrutorJogador.Opcoes;
            for (int i = 0; i < opcoes.Length; i++)
                if (!string.IsNullOrEmpty(opcoes[i].id)) idsEstacoes.Add(opcoes[i].id);

            for (int i = 0; i < todas.Count; i++)
            {
                DecoracaoDefinicao deco = todas[i];
                Assert.That(deco, Is.Not.Null, "Definição nula no índice " + i);
                Assert.That(deco.id, Is.Not.Null.And.Not.Empty);
                Assert.That(deco.id.StartsWith("deco_", StringComparison.Ordinal), Is.True,
                    "Id sem prefixo deco_: " + deco.id);
                Assert.That(vistos.Add(deco.id), Is.True, "Id repetido em BancoDecoracoes: " + deco.id);
                Assert.That(BancoDecoracoes.De(deco.id), Is.SameAs(deco));
                Assert.That(BancoItens.Item(deco.id), Is.Null, "Id colide com BancoItens: " + deco.id);
                Assert.That(idsPecas.Contains(deco.id), Is.False, "Id colide com BancoPecas: " + deco.id);
                Assert.That(BancoPecas.De(deco.id), Is.Null, "BancoPecas.De reconheceu decoração: " + deco.id);
                Assert.That(idsEstacoes.Contains(deco.id), Is.False, "Id colide com ConstrutorJogador.Opcoes: " + deco.id);
            }

            Assert.That(BancoDecoracoes.De(null), Is.Null);
            Assert.That(BancoDecoracoes.De(""), Is.Null);
            Assert.That(BancoDecoracoes.De("deco_nao_existe"), Is.Null);
        }

        [Test]
        public void CustosUsamIngredientesExistentesDeUmASeisENoMaximoTres()
        {
            IReadOnlyList<DecoracaoDefinicao> todas = BancoDecoracoes.Todas;
            for (int i = 0; i < todas.Count; i++)
            {
                DecoracaoDefinicao deco = todas[i];
                Assert.That(deco.custo, Is.Not.Null, "Custo nulo em " + deco.id);
                Assert.That(deco.custo.Length, Is.InRange(1, 3), "Quantidade de ingredientes fora de 1..3 em " + deco.id);

                var ingredientesVistos = new HashSet<string>(StringComparer.Ordinal);
                for (int j = 0; j < deco.custo.Length; j++)
                {
                    Ingrediente ing = deco.custo[j];
                    Assert.That(ing.id, Is.Not.Null.And.Not.Empty, "Ingrediente vazio em " + deco.id);
                    Assert.That(ingredientesVistos.Add(ing.id), Is.True,
                        "Ingrediente repetido em " + deco.id + ": " + ing.id);
                    Assert.That(BancoItens.Item(ing.id), Is.Not.Null,
                        "Ingrediente inexistente em BancoItens (" + deco.id + "): " + ing.id);
                    Assert.That(ing.quantidade, Is.InRange(1, 6),
                        "Quantidade fora de 1..6 em " + deco.id + " (" + ing.id + ")");
                }
            }
        }

        [Test]
        public void MedidasEstaoNasFaixasEsperadas()
        {
            IReadOnlyList<DecoracaoDefinicao> todas = BancoDecoracoes.Todas;
            for (int i = 0; i < todas.Count; i++)
            {
                DecoracaoDefinicao deco = todas[i];
                Assert.That(deco.raio, Is.InRange(0.05f, 0.95f), "Raio fora de 0,05..0,95 em " + deco.id);
                Assert.That(deco.altura, Is.InRange(0.05f, 2.2f), "Altura fora de 0,05..2,2 em " + deco.id);

                MedidaDecoracao medida = BancoDecoracoes.Medidas(deco.id);
                Assert.That(medida.raio, Is.EqualTo(deco.raio).Within(0.0001f));
                Assert.That(medida.altura, Is.EqualTo(deco.altura).Within(0.0001f));
            }
        }

        [Test]
        public void MedidasDevolvePadraoParaDesconhecidoENaoAloca()
        {
            Assert.That(BancoDecoracoes.Medidas, Is.Not.Null);

            MedidaDecoracao desconhecido = BancoDecoracoes.Medidas("deco_desconhecida");
            Assert.That(desconhecido.raio, Is.EqualTo(0.3f).Within(0.0001f));
            Assert.That(desconhecido.altura, Is.EqualTo(0.5f).Within(0.0001f));

            MedidaDecoracao vazio = BancoDecoracoes.Medidas("");
            Assert.That(vazio.raio, Is.EqualTo(0.3f).Within(0.0001f));
            Assert.That(vazio.altura, Is.EqualTo(0.5f).Within(0.0001f));

            MedidaDecoracao nulo = BancoDecoracoes.Medidas(null);
            Assert.That(nulo.raio, Is.EqualTo(0.3f).Within(0.0001f));
            Assert.That(nulo.altura, Is.EqualTo(0.5f).Within(0.0001f));

            IReadOnlyList<DecoracaoDefinicao> todas = BancoDecoracoes.Todas;
            string primeiroId = todas[0].id;
            string ultimoId = todas[todas.Count - 1].id;

            // Aquecimento antes da medição de GC.
            for (int i = 0; i < 20; i++)
            {
                BancoDecoracoes.Medidas(primeiroId);
                BancoDecoracoes.Medidas(ultimoId);
                BancoDecoracoes.Medidas("deco_desconhecida");
                BancoDecoracoes.Medidas(null);
            }

            float soma = 0f;
            Action acao = () =>
            {
                for (int i = 0; i < 200; i++)
                {
                    MedidaDecoracao a = BancoDecoracoes.Medidas(primeiroId);
                    MedidaDecoracao b = BancoDecoracoes.Medidas(ultimoId);
                    MedidaDecoracao c = BancoDecoracoes.Medidas("deco_desconhecida");
                    MedidaDecoracao d = BancoDecoracoes.Medidas(null);
                    soma += a.raio + b.altura + c.raio + d.altura;
                }
            };
            int primeira = ContadorLixo.Alocacoes(acao);
            int lixo = ContadorLixo.Alocacoes(acao);
            TestContext.WriteLine($"lixo das medidas: {primeira} alocação(ões) na 1ª vez e {lixo} na 2ª (800 consultas cada)");

            Assert.That(soma, Is.GreaterThan(0f));
            Assert.That(lixo, Is.Zero, "BancoDecoracoes.Medidas não deve alocar memória.");
        }

        [Test]
        public void NomeUsaChaveDecoracaoCerta()
        {
            IReadOnlyList<DecoracaoDefinicao> todas = BancoDecoracoes.Todas;
            for (int i = 0; i < todas.Count; i++)
            {
                DecoracaoDefinicao deco = todas[i];
                string esperado = Textos.T("decoracao." + deco.id);
                Assert.That(deco.Nome, Is.EqualTo(esperado), "Nome não veio da chave decoracao." + deco.id);
            }
        }

        /// <summary>O raio e a altura decidem onde a decoração cabe: precisam ser os do modelo, não um palpite.</summary>
        [Test]
        public void MedidasDoCatalogoSaoAsDosPrefabs()
        {
            IReadOnlyList<DecoracaoDefinicao> todas = BancoDecoracoes.Todas;
            for (int i = 0; i < todas.Count; i++)
            {
                GameObject prefab = Resources.Load<GameObject>("Modelos/Decoracoes/" + todas[i].id);
                Assert.That(prefab, Is.Not.Null, "Falta o prefab de " + todas[i].id + ": rode MontarDecoracoes.Montar.");
                GameObject objeto = Object.Instantiate(prefab, Vector3.zero, Quaternion.identity);
                try
                {
                    Renderer[] desenhos = objeto.GetComponentsInChildren<Renderer>(true);
                    Bounds limites = desenhos[0].bounds;
                    for (int r = 1; r < desenhos.Length; r++) limites.Encapsulate(desenhos[r].bounds);
                    if (todas[i].Retangulo)
                    {
                        Assert.That(todas[i].meiaLargura, Is.EqualTo(limites.size.x * 0.5f).Within(0.01f), "Largura diferente do modelo: " + todas[i].id);
                        Assert.That(todas[i].meioFundo, Is.EqualTo(limites.size.z * 0.5f).Within(0.01f), "Fundo diferente do modelo: " + todas[i].id);
                    }
                    else
                        Assert.That(todas[i].raio, Is.EqualTo(Mathf.Max(limites.size.x, limites.size.z) * 0.5f).Within(0.01f), "Raio diferente do modelo: " + todas[i].id);
                    Assert.That(todas[i].altura, Is.EqualTo(limites.size.y).Within(0.02f), "Altura diferente do modelo: " + todas[i].id);
                }
                finally { Object.DestroyImmediate(objeto); }
            }
        }

        [Test]
        public void PrefabsDasDecoracoesExistemEAtendemContratoVisual()
        {
            IReadOnlyList<DecoracaoDefinicao> todas = BancoDecoracoes.Todas;
            for (int i = 0; i < todas.Count; i++)
            {
                DecoracaoDefinicao deco = todas[i];
                GameObject prefab = Resources.Load<GameObject>("Modelos/Decoracoes/" + deco.id);
                if (prefab == null)
                {
                    Assert.Fail("Falta Resources/Modelos/Decoracoes/" + deco.id +
                        ".prefab: rode MontarDecoracoes.Montar (menu Jogo > Montar decorações).");
                }

                Assert.That(prefab.GetComponentsInChildren<Collider>(true).Length, Is.Zero,
                    "Prefab não pode ter colisor: " + deco.id);
                Assert.That(prefab.GetComponentsInChildren<Light>(true).Length, Is.Zero,
                    "Prefab não pode ter luz: " + deco.id);
                Assert.That(prefab.GetComponentsInChildren<MonoBehaviour>(true).Length, Is.Zero,
                    "Prefab não pode ter MonoBehaviour: " + deco.id);

                Transform[] partes = prefab.GetComponentsInChildren<Transform>(true);
                for (int p = 0; p < partes.Length; p++)
                {
                    Assert.That(partes[p].gameObject.isStatic, Is.False,
                        "Prefab não pode ter objeto Static: " + deco.id + "/" + partes[p].name);
                }

                Renderer[] renderers = prefab.GetComponentsInChildren<Renderer>(true);
                Assert.That(renderers.Length, Is.GreaterThan(0), "Prefab sem Renderer: " + deco.id);
                for (int r = 0; r < renderers.Length; r++)
                {
                    Material[] mats = renderers[r].sharedMaterials;
                    Assert.That(mats, Is.Not.Null.And.Not.Empty, "Renderer sem material em " + deco.id);
                    for (int m = 0; m < mats.Length; m++)
                    {
                        Material mat = mats[m];
                        Assert.That(mat, Is.Not.Null, "Material nulo em " + deco.id);
                        Assert.That(mat.shader, Is.Not.Null, "Shader nulo em " + deco.id);
                        Assert.That(mat.shader.name, Is.EqualTo("Jogo/Toon"),
                            "Material deve usar Jogo/Toon em " + deco.id + " (usando " + mat.shader.name + ")");
                        Assert.That(mat.HasProperty("_BaseMap"), Is.True, "Shader sem _BaseMap em " + deco.id);
                        Assert.That(mat.GetTexture("_BaseMap"), Is.Not.Null, "Material sem _BaseMap em " + deco.id);
                        Assert.That(mat.enableInstancing, Is.True,
                            "Material precisa de GPU Instancing ligado em " + deco.id + ": " + mat.name);
                    }
                }

                GameObject instancia = Object.Instantiate(prefab, Vector3.zero, Quaternion.identity);
                try
                {
                    Renderer[] instRenderers = instancia.GetComponentsInChildren<Renderer>(true);
                    Bounds limites = instRenderers[0].bounds;
                    for (int r = 1; r < instRenderers.Length; r++)
                        limites.Encapsulate(instRenderers[r].bounds);

                    Assert.That(limites.min.y, Is.InRange(-0.01f, 0.01f),
                        "Base do prefab fora de y = 0 em " + deco.id + " (min.y = " + limites.min.y + ")");
                }
                finally
                {
                    Object.DestroyImmediate(instancia);
                }
            }
        }
    }
}

using System.Collections.Generic;
using Jogo.Core;
using Jogo.Ferramentas;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Jogo.Testes
{
    /// <summary>V2-02: leme, motor e tanque de combustível (MontarNavegacao).</summary>
    public class ModelosNavegacaoTestes
    {
        private const float Meia = MedidasJangada.Celula * 0.5f;
        private GameObject objeto;

        [TearDown]
        public void Apagar()
        {
            if (objeto != null) Object.DestroyImmediate(objeto);
        }

        private GameObject Criar(string nome)
        {
            var prefab = Resources.Load<GameObject>("Modelos/Estacoes/" + nome);
            Assert.IsNotNull(prefab, nome + ".prefab não existe: rode MontarNavegacao.Montar");
            return objeto = Object.Instantiate(prefab, Vector3.zero, Quaternion.identity);
        }

        /// <summary>Os vértices no mundo. O Renderer.bounds não serve: a caixa dele cresce quando o objeto gira.</summary>
        private static List<Vector3> Vertices(Transform raiz)
        {
            var pontos = new List<Vector3>();
            foreach (MeshFilter filtro in raiz.GetComponentsInChildren<MeshFilter>(true))
                foreach (Vector3 v in filtro.sharedMesh.vertices) pontos.Add(filtro.transform.TransformPoint(v));
            Assert.Greater(pontos.Count, 0, raiz.name + " sem malha");
            return pontos;
        }

        private static Bounds Caixa(List<Vector3> pontos)
        {
            var b = new Bounds(pontos[0], Vector3.zero);
            foreach (Vector3 p in pontos) b.Encapsulate(p);
            return b;
        }

        private static int Triangulos(GameObject alvo)
        {
            int total = 0;
            foreach (MeshFilter filtro in alvo.GetComponentsInChildren<MeshFilter>(true))
                for (int s = 0; s < filtro.sharedMesh.subMeshCount; s++) total += (int)filtro.sharedMesh.GetIndexCount(s) / 3;
            return total;
        }

        [TestCase("leme")]
        [TestCase("motor")]
        [TestCase("tanque_combustivel")]
        public void SoTemOQueUmaEstacaoPrecisa(string nome)
        {
            GameObject alvo = Criar(nome);
            Collider[] colisores = alvo.GetComponentsInChildren<Collider>(true);
            Assert.AreEqual(1, colisores.Length);
            Assert.IsInstanceOf<BoxCollider>(colisores[0]);
            Assert.AreSame(alvo, colisores[0].gameObject, "o colisor fica na raiz, e não na peça que gira");
            var caixa = (BoxCollider)colisores[0];
            Assert.GreaterOrEqual(caixa.center.x - caixa.size.x * 0.5f, -Meia);
            Assert.LessOrEqual(caixa.center.x + caixa.size.x * 0.5f, Meia);
            Assert.GreaterOrEqual(caixa.center.z - caixa.size.z * 0.5f, -Meia);
            if (nome != "motor") Assert.LessOrEqual(caixa.center.z + caixa.size.z * 0.5f, Meia);

            Assert.IsEmpty(alvo.GetComponentsInChildren<Light>(true));
            Assert.IsEmpty(alvo.GetComponentsInChildren<MonoBehaviour>(true));
            foreach (Transform t in alvo.GetComponentsInChildren<Transform>(true))
                Assert.AreEqual((StaticEditorFlags)0, GameObjectUtility.GetStaticEditorFlags(t.gameObject), t.name);

            var materiais = new HashSet<Material>();
            foreach (MeshRenderer desenho in alvo.GetComponentsInChildren<MeshRenderer>(true))
                foreach (Material m in desenho.sharedMaterials)
                {
                    Assert.IsNotNull(m, desenho.name);
                    Assert.AreEqual("Jogo/Toon", m.shader.name);
                    // Madeira e corda são as da jangada (aprovadas, sem instancing); os outros precisam dele.
                    if (m.name != "MadeiraJangada" && m.name != "CordaJangada") Assert.IsTrue(m.enableInstancing, m.name);
                    materiais.Add(m);
                }
            Assert.LessOrEqual(materiais.Count, 2);
        }

        [Test]
        public void Leme_MedidasELimites()
        {
            GameObject leme = Criar("leme");
            Bounds b = Caixa(Vertices(leme.transform));
            Assert.AreEqual(0f, b.min.y, 0.02f, "a coluna apoia no piso");
            Assert.LessOrEqual(Mathf.Max(-b.min.x, b.max.x, -b.min.z, b.max.z), Meia, "cabe na célula");
            Assert.LessOrEqual(Triangulos(leme), MontarNavegacao.LimiteLeme);

            Transform roda = leme.transform.Find("Roda");
            Assert.IsNotNull(roda);
            Assert.AreEqual(1f, roda.localPosition.y, 0.001f);
            Assert.Less(roda.localPosition.z, 0f, "fica do lado de quem pilota (-Z)");
            // O diâmetro é medido no plano da roda, sem a inclinação.
            float maior = 0f;
            foreach (Vector3 p in Vertices(roda))
            {
                Vector3 local = roda.InverseTransformPoint(p);
                maior = Mathf.Max(maior, Mathf.Abs(local.x), Mathf.Abs(local.y));
            }
            Assert.AreEqual(0.375f, maior, 0.01f, "roda de 0,75 m");
        }

        [Test]
        public void Motor_MedidasELimites()
        {
            GameObject motor = Criar("motor");
            Bounds b = Caixa(Vertices(motor.transform));
            Assert.AreEqual(-0.7f, b.min.y, 0.02f, "a haste desce 0,7 m");
            Assert.GreaterOrEqual(b.min.x, -Meia);
            Assert.LessOrEqual(b.max.x, Meia);
            Assert.GreaterOrEqual(b.min.z, -Meia, "só pode passar da borda para a frente (+Z)");
            Assert.LessOrEqual(Triangulos(motor), MontarNavegacao.LimiteMotor);
            Transform helice = motor.transform.Find("Helice"), escape = motor.transform.Find("Escape");
            Assert.IsNotNull(helice);
            Assert.IsNotNull(escape);
            Assert.Less(helice.localPosition.y, 0f, "a hélice fica na água");
            Assert.Greater(helice.localPosition.z, Meia, "e fora da jangada");
            Assert.AreEqual(b.max.y, escape.localPosition.y, 0.02f, "a fumaça sai da ponta do cano");
        }

        [Test]
        public void Tanque_ApoiadoECentrado()
        {
            Bounds b = Caixa(Vertices(Criar("tanque_combustivel").transform));
            Assert.AreEqual(0f, b.min.y, 0.02f);
            Assert.AreEqual(0.62f, Mathf.Max(b.size.x, b.size.z), 0.01f);
            Assert.AreEqual(0f, b.center.x, 0.01f);
            Assert.AreEqual(0f, b.center.z, 0.01f);
        }

        /// <summary>Com o pivô fora do centro, a roda ou a hélice giraria "de lado".</summary>
        [TestCase("leme", "Roda")]
        [TestCase("motor", "Helice")]
        public void PecaQueGira_FicaNoLugar(string prefab, string peca)
        {
            Transform parte = Criar(prefab).transform.Find(peca);
            Assert.IsNotNull(parte);
            Quaternion inicial = parte.localRotation;
            Vector3 centro = Media(Vertices(parte));
            float maiorDesvio = 0f, maiorMovimento = 0f;
            List<Vector3> parado = Vertices(parte);
            for (int passo = 1; passo < 8; passo++)
            {
                parte.localRotation = inicial * Quaternion.Euler(0f, 0f, passo * 45f);
                List<Vector3> girado = Vertices(parte);
                maiorDesvio = Mathf.Max(maiorDesvio, Vector3.Distance(centro, Media(girado)));
                for (int i = 0; i < girado.Count; i++) maiorMovimento = Mathf.Max(maiorMovimento, Vector3.Distance(parado[i], girado[i]));
            }
            TestContext.WriteLine($"{peca}: o centro andou no máximo {maiorDesvio * 1000f:0.0} mm em 7 passos de 45°");
            Assert.Greater(maiorMovimento, 0.1f, "a peça precisa ter girado: senão, o teste não provaria nada");
            Assert.LessOrEqual(maiorDesvio, 0.02f);
        }

        private static Vector3 Media(List<Vector3> pontos)
        {
            Vector3 soma = Vector3.zero;
            foreach (Vector3 p in pontos) soma += p;
            return soma / pontos.Count;
        }

        /// <summary>
        /// Madeira e corda têm cor de vértice branca (a cor vem da textura) e o metal usa várias cores. Isso confere o
        /// material de cada parte da malha e barra o erro antigo, que gravava as UVs no lugar das cores.
        /// </summary>
        [TestCase("leme")]
        [TestCase("motor")]
        public void CadaParteDaMalhaTemOMaterialCerto(string nome)
        {
            int partesConferidas = 0;
            foreach (MeshRenderer desenho in Criar(nome).GetComponentsInChildren<MeshRenderer>(true))
            {
                Mesh malha = desenho.GetComponent<MeshFilter>().sharedMesh;
                Color32[] cores = malha.colors32;
                Assert.AreEqual(malha.vertexCount, cores.Length, desenho.transform.parent.name + " sem cor de vértice");
                for (int s = 0; s < malha.subMeshCount; s++)
                {
                    var usadas = new HashSet<Color32>();
                    foreach (int v in malha.GetIndices(s)) usadas.Add(cores[v]);
                    string material = desenho.sharedMaterials[s].name;
                    if (material == "CorDeVertice") Assert.Greater(usadas.Count, 1, "o metal usa mais de uma cor");
                    else
                    {
                        Assert.That(material, Is.EqualTo("MadeiraJangada").Or.EqualTo("CordaJangada"));
                        Assert.AreEqual(1, usadas.Count, material + " não pode ter cores diferentes");
                        Assert.IsTrue(usadas.Contains(new Color32(255, 255, 255, 255)), material + " precisa ser branco");
                    }
                    partesConferidas++;
                }
            }
            Assert.AreEqual(3, partesConferidas, "base com 2 partes e a peça que gira com 1");
        }
    }
}

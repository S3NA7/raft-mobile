using System.Reflection;
using Jogo.Jogador;
using NUnit.Framework;
using UnityEngine;

namespace Jogo.Testes
{
    /// <summary>
    /// Mãos tortas no nado e polegar solto (Arthur, 30/11/2026).
    /// Nado: o punho dobrava quase em ângulo reto, porque a mão seguia só a câmera e não olhava para o antebraço.
    /// Polegar: mede a PONTA da malha até o cabo. As juntas não servem: na mão aberta, a junta do polegar já fica a
    /// ~84 mm da junta dos outros dedos.
    /// </summary>
    public class PoseBracosTestes
    {
        /// <summary>No nado, uma mão de verdade quase acompanha o antebraço (o modelo em descanso já dobra ~17°).</summary>
        private const float DobraMaxima = 35f;
        /// <summary>Raio do cabo + grossura do dedo, com folga: a ponta encosta no cabo.</summary>
        private const float DistanciaDoCabo = 0.045f;
        private const float MaiorEsticada = 1.8f;

        private GameObject camera;
        private Transform mao;
        private BracosPrimeiraPessoa bracos;
        private SkinnedMeshRenderer direito, esquerdo;
        private Mesh malha;
        private Vector3[] descansoDireito, descansoEsquerdo;
        private int pontaPolegar;
        private readonly int[] pontasDedos = new int[4];

        [SetUp]
        public void Montar()
        {
            var prefab = Resources.Load<GameObject>("Modelos/Personagens/Bracos");
            Assert.IsNotNull(prefab, "falta Bracos.prefab: rode MontarPersonagens.MontarBracos");
            camera = new GameObject("Camera (teste)");
            mao = new GameObject("Mao").transform;
            mao.SetParent(camera.transform, false);
            mao.localPosition = ProjecaoMao.PosicaoReferencia;
            mao.localRotation = ProjecaoMao.GiroRepouso;
            GameObject objeto = Object.Instantiate(prefab, mao);
            if (!objeto.TryGetComponent(out bracos)) bracos = objeto.AddComponent<BracosPrimeiraPessoa>();
            foreach (SkinnedMeshRenderer d in objeto.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (d.name == "D_Malha") direito = d;
                if (d.name == "E_Malha") esquerdo = d;
            }
            Assert.IsNotNull(direito);
            Assert.IsNotNull(esquerdo);
            malha = new Mesh();
            descansoDireito = Assar(direito);
            descansoEsquerdo = Assar(esquerdo);
            pontaPolegar = Ponta("D_Polegar", "D_PolegarPonta");
            for (int i = 0; i < 4; i++) pontasDedos[i] = Ponta("D_Dedo" + i, "D_Dedo" + i + "Ponta");
            Assert.IsTrue(bracos.Preparar(mao));
        }

        [TearDown]
        public void Desmontar()
        {
            Object.DestroyImmediate(malha);
            Object.DestroyImmediate(camera);
        }

        private Vector3[] Assar(SkinnedMeshRenderer desenho)
        {
            desenho.BakeMesh(malha, true);
            return malha.vertices;
        }

        private static Transform Osso(SkinnedMeshRenderer desenho, string nome)
        {
            foreach (Transform osso in desenho.bones) if (osso.name == nome) return osso;
            Assert.Fail("osso não encontrado: " + nome);
            return null;
        }

        /// <summary>No descanso, o vértice da ponta: entre os mais perto do último osso, o mais longe do primeiro.</summary>
        private int Ponta(string primeiro, string ultimo)
        {
            Vector3 inicio = Osso(direito, primeiro).position;
            Transform ossoPonta = Osso(direito, ultimo);
            int melhor = -1;
            float maior = -1f;
            for (int v = 0; v < descansoDireito.Length; v++)
            {
                Vector3 ponto = direito.transform.TransformPoint(descansoDireito[v]);
                float ate = (ponto - ossoPonta.position).sqrMagnitude;
                bool deste = true;
                foreach (Transform osso in direito.bones)
                    if (osso != ossoPonta && (ponto - osso.position).sqrMagnitude < ate) { deste = false; break; }
                float longe = (ponto - inicio).magnitude;
                if (!deste || longe <= maior) continue;
                maior = longe;
                melhor = v;
            }
            Assert.GreaterOrEqual(melhor, 0, "não achei a ponta de " + ultimo);
            return melhor;
        }

        private float MaiorAresta(SkinnedMeshRenderer desenho, Vector3[] antes)
        {
            Vector3[] agora = Assar(desenho);
            int[] triangulos = malha.triangles;
            float maior = 0f;
            for (int i = 0; i < triangulos.Length; i++)
            {
                int a = triangulos[i], b = triangulos[i % 3 == 2 ? i - 2 : i + 1];
                float comprimento = Vector3.Distance(antes[a], antes[b]);
                if (comprimento > 0.004f) maior = Mathf.Max(maior, Vector3.Distance(agora[a], agora[b]) / comprimento);
            }
            Assert.Greater(maior, 0.9f, "não mediu a malha");
            return maior;
        }

        /// <summary>Ângulo entre o antebraço e a mão (do punho até o começo dos dedos).</summary>
        private static float Dobra(SkinnedMeshRenderer desenho, string lado)
        {
            Vector3 punho = Osso(desenho, lado + "Punho").position;
            Vector3 dedos = Vector3.zero;
            for (int i = 0; i < 4; i++) dedos += Osso(desenho, lado + "Dedo" + i).position * 0.25f;
            return Vector3.Angle(punho - Osso(desenho, lado + "Cotovelo").position, dedos - punho);
        }

        [Test]
        public void Nado_OPunhoNaoDobraDemais_ENadaEstica()
        {
            float maiorDobra = 0f, maiorEsticada = 0f;
            string onde = "";
            foreach (float intensidade in new[] { 0f, 0.5f, 1f })
                for (int passo = 0; passo < 40; passo++)
                {
                    float fase = passo / 40f;
                    bracos.Atualizar(1f, 1f, fase, intensidade, 0.5f, fase * 6f, 0f);
                    float d = Dobra(direito, "D_"), e = Dobra(esquerdo, "E_");
                    if (Mathf.Max(d, e) > maiorDobra)
                    {
                        maiorDobra = Mathf.Max(d, e);
                        onde = $"{(d > e ? "direita" : "esquerda")}, fase {fase:0.00}, intensidade {intensidade:0.0}";
                    }
                    maiorEsticada = Mathf.Max(maiorEsticada, Mathf.Max(MaiorAresta(direito, descansoDireito),
                        MaiorAresta(esquerdo, descansoEsquerdo)));
                }
            TestContext.WriteLine($"nado: maior dobra do punho {maiorDobra:0}° (mão {onde}); aresta mais esticada {maiorEsticada:0.00}x");
            Assert.LessOrEqual(maiorDobra, DobraMaxima, "punho dobrado demais no nado: mão " + onde);
            Assert.LessOrEqual(maiorEsticada, MaiorEsticada);
        }

        [Test]
        public void SegurandoUmCabo_APontaDoPolegarEncostaNele_ComoOsOutrosDedos()
        {
            for (int i = 0; i < 10; i++) bracos.Atualizar(1f, 0f, 0f, 0f, 0f, 0f, 1f);
            var giro = (Quaternion)typeof(BracosPrimeiraPessoa)
                .GetField("GiroFerramenta", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
            var cabo = new Ray(mao.position, mao.rotation * giro * Vector3.up); // os itens ficam em pé na pega
            Vector3[] agora = Assar(direito);
            float polegar = AteOCabo(cabo, agora[pontaPolegar]);
            float dedos = 0f;
            for (int i = 0; i < 4; i++) dedos = Mathf.Max(dedos, AteOCabo(cabo, agora[pontasDedos[i]]));
            TestContext.WriteLine($"segurando: ponta do polegar a {polegar * 1000f:0} mm do cabo; o dedo mais afastado, a {dedos * 1000f:0} mm");
            Assert.LessOrEqual(dedos, DistanciaDoCabo, "os dedos precisam estar no cabo: senão, a medida do polegar não vale");
            Assert.LessOrEqual(polegar, DistanciaDoCabo, "o polegar está solto, longe do cabo");
        }

        private float AteOCabo(Ray cabo, Vector3 vertice) =>
            Vector3.Cross(cabo.direction, direito.transform.TransformPoint(vertice) - cabo.origin).magnitude;

        [Test]
        public void NadarNaoCriaLixo()
        {
            void Ciclo()
            {
                for (int i = 0; i < 40; i++) bracos.Atualizar(0.02f, i / 40f, i / 40f, 1f, 0.5f, i, 0.5f);
            }
            Qualidade.ContadorLixo.Alocacoes(Ciclo); // aquece
            Assert.AreEqual(0, Qualidade.ContadorLixo.Alocacoes(Ciclo));
        }
    }
}

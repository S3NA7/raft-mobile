using System.Collections.Generic;
using Jogo.Construcao;
using NUnit.Framework;
using Unity.Collections;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Jogo.Testes
{
    /// <summary>Diagnóstico da vista 11: compara dados reais antes/depois do combinador em dois setores.</summary>
    public class AguaCombinadorTestes
    {
        private struct Amostra
        {
            public Vector3 posicao, normal, tangente;
            public Vector2 uv;
            public float sinal;
        }

        [Test]
        public void Combinador_PreservaPosicaoUvNormalETangenteNaFronteiraDeSetores()
        {
            var raiz = new GameObject("Prova A8 setores");
            var malhasCriadas = new List<Mesh>();
            var esperadas = new List<Amostra>();
            Material material = null;
            try
            {
                material = new Material(Shader.Find("Jogo/Toon"));
                raiz.transform.SetPositionAndRotation(new Vector3(25, -0.3f, -50), Quaternion.Euler(3, 23, 2));
                var combinador = raiz.AddComponent<CombinadorMalhasJangada>();
                for (int setor = -1; setor <= 0; setor++)
                {
                    var objeto = new GameObject("Peça da prova");
                    objeto.transform.SetParent(raiz.transform, false);
                    objeto.transform.localPosition = new Vector3(setor * 2 + 1, 0, 0);
                    objeto.transform.localScale = new Vector3(1, 0.8f, 1.4f);
                    var malha = new Mesh();
                    malhasCriadas.Add(malha);
                    malha.vertices = new[] { new Vector3(-1, 0, -1), new Vector3(1, 0, -1),
                        new Vector3(-1, 0, 1), new Vector3(1, 0, 1) };
                    malha.normals = new[] { Vector3.up, Vector3.up, Vector3.up, Vector3.up };
                    malha.tangents = new[] { new Vector4(1, 0, 0, 1), new Vector4(1, 0, 0, 1),
                        new Vector4(1, 0, 0, 1), new Vector4(1, 0, 0, 1) };
                    malha.uv = new[] { Vector2.zero, Vector2.right, Vector2.up, Vector2.one };
                    malha.triangles = new[] { 0, 2, 1, 2, 3, 1 };
                    malha.RecalculateBounds();
                    objeto.AddComponent<MeshFilter>().sharedMesh = malha;
                    objeto.AddComponent<MeshRenderer>().sharedMaterial = material;
                    Ler(malha, objeto.transform.localToWorldMatrix, esperadas);
                    combinador.RegistrarPeca(objeto, new Vector2Int(setor, 0), 0);
                }
                // Dois setores: o combinador processa um por quadro.
                // Por reflexão: no modo de edição o Unity recusa SendMessage em LateUpdate (ShouldRunBehaviour).
                System.Reflection.MethodInfo quadro = typeof(CombinadorMalhasJangada).GetMethod("LateUpdate",
                    System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public);
                quadro.Invoke(combinador, null); quadro.Invoke(combinador, null);
                Assert.That(combinador.QuantidadeChunksAtivos, Is.EqualTo(2));
                var obtidas = new List<Amostra>();
                foreach (MeshFilter filtro in raiz.transform.Find("MalhasCombinadas").GetComponentsInChildren<MeshFilter>())
                {
                    malhasCriadas.Add(filtro.sharedMesh);
                    Ler(filtro.sharedMesh, filtro.transform.localToWorldMatrix, obtidas);
                }
                Assert.That(obtidas.Count, Is.EqualTo(esperadas.Count));
                float maiorErro = 0f;
                foreach (Amostra obtida in obtidas)
                {
                    // Na aresta há dois vértices coincidentes com UV diferente: casar também o UV.
                    float menorErro = float.PositiveInfinity;
                    foreach (Amostra esperada in esperadas)
                    {
                        float erro = Vector3.Distance(obtida.posicao, esperada.posicao)
                            + Vector3.Distance(obtida.normal, esperada.normal)
                            + Vector3.Distance(obtida.tangente, esperada.tangente)
                            + Vector2.Distance(obtida.uv, esperada.uv) + Mathf.Abs(obtida.sinal - esperada.sinal);
                        menorErro = Mathf.Min(menorErro, erro);
                    }
                    maiorErro = Mathf.Max(maiorErro, menorErro);
                }
                Assert.That(maiorErro, Is.LessThan(0.0002f));
                TestContext.WriteLine("A8 fronteira de setores: 8 vértices, erro máximo posição/UV/normal/tangente=" + maiorErro);
            }
            finally
            {
                // Liberar antes do MonoBehaviour evita Destroy retardado no EditMode.
                foreach (Mesh malha in malhasCriadas) if (malha != null) Object.DestroyImmediate(malha);
                Object.DestroyImmediate(raiz);
                if (material != null) Object.DestroyImmediate(material);
            }
        }

        private void Ler(Mesh malha, Matrix4x4 matriz, List<Amostra> destino)
        {
            using (Mesh.MeshDataArray dados = MeshUtility.AcquireReadOnlyMeshData(malha))
            using (var vertices = new NativeArray<Vector3>(dados[0].vertexCount, Allocator.Temp))
            using (var normais = new NativeArray<Vector3>(dados[0].vertexCount, Allocator.Temp))
            using (var tangentes = new NativeArray<Vector4>(dados[0].vertexCount, Allocator.Temp))
            using (var uv = new NativeArray<Vector2>(dados[0].vertexCount, Allocator.Temp))
            {
                dados[0].GetVertices(vertices); dados[0].GetNormals(normais);
                dados[0].GetTangents(tangentes); dados[0].GetUVs(0, uv);
                for (int i = 0; i < vertices.Length; i++)
                    destino.Add(new Amostra { posicao = matriz.MultiplyPoint3x4(vertices[i]),
                        normal = matriz.inverse.transpose.MultiplyVector(normais[i]).normalized,
                        tangente = matriz.MultiplyVector((Vector3)tangentes[i]).normalized,
                        uv = uv[i], sinal = tangentes[i].w });
            }
        }
    }
}

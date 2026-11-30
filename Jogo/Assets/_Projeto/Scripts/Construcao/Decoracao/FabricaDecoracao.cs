using System;
using System.Collections.Generic;
using Jogo.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace Jogo.Construcao
{
    /// <summary>
    /// Carrega (com cache por id) e instancia os modelos visuais das decorações livres a partir de
    /// <c>Resources/Modelos/Decoracoes/&lt;id&gt;</c>. Sem o prefab, monta uma caixa simples do tamanho da
    /// definição, apoiada em y = 0 e sem colisor. Só deve ser chamada ao criar a decoração ou o fantasma.
    /// </summary>
    public static class FabricaDecoracao
    {
        private const string PrefixoRecursos = "Modelos/Decoracoes/";
        private const float RaizDeDois = 1.4142135f;
        private const float AlturaMinimaSombra = 0.4f;

        private static readonly Dictionary<string, GameObject> cachePrefabs =
            new Dictionary<string, GameObject>(StringComparer.Ordinal);
        private static Mesh malhaCubo;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void LimparCache()
        {
            cachePrefabs.Clear();
            malhaCubo = null;
        }

        /// <summary>
        /// Cria o modelo visual da decoração na origem local de <paramref name="pai"/>.
        /// Usa o prefab em <c>Resources/Modelos/Decoracoes/&lt;id&gt;</c> quando disponível;
        /// sem prefab, uma caixa simples com as medidas da definição e sem colisor.
        /// </summary>
        public static GameObject CriarModelo(string id, Transform pai)
        {
            GameObject prefab = ObterPrefab(id);
            if (prefab != null)
            {
                GameObject instancia = UnityEngine.Object.Instantiate(prefab, pai, false);
                instancia.name = "Decoracao_" + id;
                instancia.transform.localPosition = Vector3.zero;
                instancia.transform.localRotation = Quaternion.identity;
                return instancia;
            }

            return CriarCaixaReserva(id, pai);
        }

        private static GameObject ObterPrefab(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            if (cachePrefabs.TryGetValue(id, out GameObject prefab))
            {
                // Se o prefab foi destruído/reimportado no editor, recarrega.
                if (ReferenceEquals(prefab, null) || prefab != null) return prefab;
            }

            prefab = Resources.Load<GameObject>(PrefixoRecursos + id);
            cachePrefabs[id] = prefab;
            return prefab;
        }

        private static GameObject CriarCaixaReserva(string id, Transform pai)
        {
            MedidaDecoracao medida = BancoDecoracoes.Medidas(id);
            float lado = Mathf.Max(0.05f, medida.raio * RaizDeDois);
            float altura = Mathf.Max(0.05f, medida.altura);

            var raiz = new GameObject("Decoracao_" + (string.IsNullOrEmpty(id) ? "desconhecida" : id));
            Transform tRaiz = raiz.transform;
            tRaiz.SetParent(pai, false);
            tRaiz.localPosition = Vector3.zero;
            tRaiz.localRotation = Quaternion.identity;
            tRaiz.localScale = Vector3.one;

            var caixa = new GameObject("Caixa");
            Transform tCaixa = caixa.transform;
            tCaixa.SetParent(tRaiz, false);
            tCaixa.localPosition = new Vector3(0f, altura * 0.5f, 0f);
            tCaixa.localRotation = Quaternion.identity;
            tCaixa.localScale = new Vector3(lado, altura, lado);

            MeshFilter mf = caixa.AddComponent<MeshFilter>();
            mf.sharedMesh = ObterMalhaCubo();

            MeshRenderer mr = caixa.AddComponent<MeshRenderer>();
            mr.sharedMaterial = FabricaConstrucao.MaterialMadeira();
            mr.shadowCastingMode = altura > AlturaMinimaSombra ? ShadowCastingMode.On : ShadowCastingMode.Off;
            mr.receiveShadows = true;

            return raiz;
        }

        private static Mesh ObterMalhaCubo()
        {
            if (malhaCubo != null) return malhaCubo;
            GameObject temp = GameObject.CreatePrimitive(PrimitiveType.Cube);
            if (temp.TryGetComponent(out MeshFilter filtro)) malhaCubo = filtro.sharedMesh;
            temp.SetActive(false);
            if (Application.isPlaying) UnityEngine.Object.Destroy(temp);
            else UnityEngine.Object.DestroyImmediate(temp);
            return malhaCubo;
        }
    }
}

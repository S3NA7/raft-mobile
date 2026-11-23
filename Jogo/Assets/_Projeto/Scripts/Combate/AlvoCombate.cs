using System.Collections.Generic;
using UnityEngine;

namespace Jogo.Combate
{
    /// <summary>Índice de alvos e colisores. Também permite um IDanificavel próprio, sem Vida.</summary>
    public sealed class AlvoCombate : MonoBehaviour
    {
        public static readonly List<AlvoCombate> Todos = new List<AlvoCombate>(128);
        private static readonly Dictionary<Collider, AlvoCombate> porColisor = new Dictionary<Collider, AlvoCombate>(256);
        [SerializeField] private MonoBehaviour receptor;
        [SerializeField, Min(0.01f)] private float raioSemColisor = 0.65f;
        [SerializeField] private Vector3 centroLocal;
        private Collider[] colisores;
        private Renderer[] desenhos;
        private MaterialPropertyBlock bloco;
        private MaterialPropertyBlock[] originais;
        private float piscada;
        private bool preparado;
        private bool piscaAqui;
        private static readonly int Cor = Shader.PropertyToID("_BaseColor");
        public IDanificavel Receptor { get; private set; }
        public Vida Vida { get; private set; }
        public bool Valido => isActiveAndEnabled && Receptor != null && Receptor.Vivo;
        public bool SemColisor => colisores == null || colisores.Length == 0;
        public Vector3 Centro => transform.TransformPoint(centroLocal);
        public float Raio
        {
            get
            {
                Vector3 escala = transform.lossyScale;
                // A sobrecarga Max(a,b,c) cria um array params; encadear duas evita lixo.
                return raioSemColisor * Mathf.Max(Mathf.Abs(escala.x), Mathf.Max(Mathf.Abs(escala.y), Mathf.Abs(escala.z)));
            }
        }

        public void Configurar(Vida vida)
        {
            Vida = vida;
            if (receptor == null) receptor = vida;
            Receptor = receptor as IDanificavel;
        }
        private void Start()
        {
            if (receptor == null) receptor = GetComponent<Vida>();
            Receptor = receptor as IDanificavel;
            Vida = GetComponent<Vida>();
            colisores = GetComponentsInChildren<Collider>(true);
            desenhos = GetComponentsInChildren<Renderer>(true);
            // O tubarão já anima sua própria piscada e o bloco de ondulação.
            piscaAqui = GetComponent<Jogo.Inimigos.Tubarao>() == null;
            originais = new MaterialPropertyBlock[desenhos.Length];
            bloco = new MaterialPropertyBlock();
            for (int i = 0; i < desenhos.Length; i++)
            {
                originais[i] = new MaterialPropertyBlock();
            }
            preparado = true;
            RegistrarColisores();
        }
        private void OnEnable()
        {
            if (!Todos.Contains(this)) Todos.Add(this);
            if (preparado) RegistrarColisores();
        }
        private void RegistrarColisores()
        { for (int i = 0; i < colisores.Length; i++) if (colisores[i] != null) porColisor[colisores[i]] = this; }
        private void OnDisable()
        {
            Todos.Remove(this);
            if (colisores != null) foreach (var c in colisores) if (c != null && porColisor.TryGetValue(c, out var a) && a == this) porColisor.Remove(c);
            if (piscada > 0f) Pintar(false);
            piscada = 0f;
        }
        public void Piscar()
        {
            var config = ConfiguracaoCombate.Atual;
            if (!preparado || !piscaAqui || config == null) return;
            if (piscada <= 0f)
                for (int i = 0; i < desenhos.Length; i++) if (desenhos[i] != null) desenhos[i].GetPropertyBlock(originais[i]);
            piscada = config.duracaoPiscada; Pintar(true);
        }
        private void Update()
        {
            if (piscada <= 0f) return;
            piscada -= Time.deltaTime;
            if (piscada <= 0f) Pintar(false);
        }
        private void Pintar(bool aceso)
        {
            for (int i = 0; i < desenhos.Length; i++)
            {
                if (desenhos[i] == null) continue;
                if (aceso)
                {
                    desenhos[i].GetPropertyBlock(bloco);
                    bloco.SetColor(Cor, ConfiguracaoCombate.Atual.corPiscada);
                    desenhos[i].SetPropertyBlock(bloco);
                }
                else desenhos[i].SetPropertyBlock(originais[i]);
            }
        }
        public static bool Tentar(Collider colisor, out AlvoCombate alvo) => porColisor.TryGetValue(colisor, out alvo);
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Limpar() { Todos.Clear(); porColisor.Clear(); }
    }
}

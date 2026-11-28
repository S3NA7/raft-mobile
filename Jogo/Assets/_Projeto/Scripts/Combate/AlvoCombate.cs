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
        private Color[] coresMateriais, coresAntesPiscada;
        private bool[] aceitaPiscada;
        private float piscada;
        private float duracaoPiscada;
        private Jogo.Inimigos.Piratas.AtiradorPirata atirador;
        private Jogo.Inimigos.Piratas.PontoFracoNavio pontoFraco;
        private bool preparado;
        private bool piscaAqui;
        private static readonly int Cor = Shader.PropertyToID("_BaseColor");
        public IDanificavel Receptor { get; private set; }
        public Vida Vida { get; private set; }
        public bool Valido => isActiveAndEnabled && Receptor != null && Receptor.Vivo;
        public bool DisponivelParaMira => Valido && (atirador == null || atirador.Exposto);
        public bool PontoFraco => pontoFraco != null;
        public TipoAlvoMira TipoMira => atirador != null && atirador.Exposto ? TipoAlvoMira.AtiradorExposto
            : PontoFraco ? TipoAlvoMira.PontoFraco : TipoAlvoMira.Comum;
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
            atirador = GetComponentInParent<Jogo.Inimigos.Piratas.AtiradorPirata>();
            pontoFraco = GetComponentInParent<Jogo.Inimigos.Piratas.PontoFracoNavio>();
            colisores = GetComponentsInChildren<Collider>(true);
            desenhos = GetComponentsInChildren<Renderer>(true);
            // O tubarão já anima sua própria piscada e o bloco de ondulação.
            piscaAqui = GetComponent<Jogo.Inimigos.Tubarao>() == null;
            originais = new MaterialPropertyBlock[desenhos.Length];
            coresMateriais = new Color[desenhos.Length];
            coresAntesPiscada = new Color[desenhos.Length];
            aceitaPiscada = new bool[desenhos.Length];
            bloco = new MaterialPropertyBlock();
            for (int i = 0; i < desenhos.Length; i++)
            {
                originais[i] = new MaterialPropertyBlock();
                var material = desenhos[i].sharedMaterial;
                aceitaPiscada[i] = material != null && material.shader != null && material.shader.name == "Jogo/Toon";
                coresMateriais[i] = aceitaPiscada[i] ? material.GetColor(Cor) : Color.white;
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
            if (!preparado || !isActiveAndEnabled || !piscaAqui || config == null) return;
            if (piscada <= 0f)
                for (int i = 0; i < desenhos.Length; i++)
                {
                    if (desenhos[i] == null || !aceitaPiscada[i]) continue;
                    desenhos[i].GetPropertyBlock(originais[i]);
                    coresAntesPiscada[i] = originais[i].HasColor(Cor) ? originais[i].GetColor(Cor) : coresMateriais[i];
                }
            duracaoPiscada = Mathf.Max(0.01f, config.duracaoPiscada * config.fatorDuracaoPiscada);
            piscada = duracaoPiscada;
            Pintar(true);
        }
        private void Update()
        {
            if (piscada <= 0f) return;
            piscada -= Time.deltaTime;
            Pintar(piscada > 0f);
        }
        private void Pintar(bool aceso)
        {
            var config = ConfiguracaoCombate.Atual;
            float peso = aceso ? Mathf.Clamp01(piscada / (duracaoPiscada * Mathf.Max(0.01f, 1f - config.fracaoPicoPiscada))) : 0f;
            Color clara = aceso ? Color.Lerp(config.corPiscada, Color.white, config.clareamentoPiscada) * config.intensidadePiscada : Color.white;
            for (int i = 0; i < desenhos.Length; i++)
            {
                if (desenhos[i] == null || !aceitaPiscada[i]) continue;
                if (aceso)
                {
                    desenhos[i].GetPropertyBlock(bloco);
                    Color cor = Color.Lerp(coresAntesPiscada[i], clara, peso);
                    cor.a = coresAntesPiscada[i].a;
                    bloco.SetColor(Cor, cor);
                    desenhos[i].SetPropertyBlock(bloco);
                }
                // Retira o override quando não havia bloco, liberando o SRP Batcher após o flash.
                else desenhos[i].SetPropertyBlock(originais[i].isEmpty ? null : originais[i]);
            }
        }
        public static bool Tentar(Collider colisor, out AlvoCombate alvo) => porColisor.TryGetValue(colisor, out alvo);
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Limpar() { Todos.Clear(); porColisor.Clear(); }
    }
}

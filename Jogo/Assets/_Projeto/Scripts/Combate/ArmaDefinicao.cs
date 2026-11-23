using Jogo.Audio;
using UnityEngine;

namespace Jogo.Combate
{
    public enum TipoArma { CorpoACorpo, Distancia, Canhao }

    [CreateAssetMenu(menuName = "Jogo/Combate/Arma")]
    public sealed class ArmaDefinicao : ScriptableObject
    {
        public string itemId;
        public TipoArma tipo;
        [Min(0f)] public float dano = 25f;
        public TipoDano tipoDano = TipoDano.Perfuracao;
        [Min(0.1f)] public float alcance = 4.5f;
        [Min(0f)] public float cadencia = 0.25f;
        [Range(0f, 60f)] public float coneGolpe = 40f;
        [Range(0f, 30f)] public float coneMira = 10f;
        [Range(0f, 1f)] public float forcaMira = 0.25f;
        public string municao;
        public Projetil prefabProjetil;
        [Min(0.1f)] public float velocidade = 30f;
        [Min(0f)] public float gravidade = 9.81f;
        [Min(0.02f)] public float duracaoProjetil = 8f;
        [Min(0f)] public float cargaMinima = 0.12f;
        [Min(0.01f)] public float cargaCompleta = 0.7f;
        [Range(0.1f, 1f)] public float velocidadeCargaMinima = 0.65f;
        [Min(1)] public int quantidadePool = 24;
        public EventoAudio audioDisparo, audioAcerto, audioErro;
    }
}

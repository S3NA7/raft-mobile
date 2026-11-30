using System;
using System.Collections.Generic;
using UnityEngine;

namespace Jogo.Core
{
    /// <summary>Um espaço da mochila, da barra ou de um baú. Vazio quando não tem id ou a quantidade é 0.</summary>
    [Serializable]
    public struct EspacoItem
    {
        public string id;
        public int quantidade;
        /// <summary>Durabilidade que resta, de 0 a 1 (1 = novo). Só conta para ferramentas e armas que gastam.</summary>
        public float durabilidade;

        public EspacoItem(string id, int quantidade, float durabilidade = 1f)
        {
            this.id = id;
            this.quantidade = quantidade;
            this.durabilidade = durabilidade;
        }

        public bool Vazio => string.IsNullOrEmpty(id) || quantidade <= 0;
    }

    /// <summary>
    /// Um amigo do cooperativo (save v4, V1-01). O anfitrião é o Id 0 e continua nos campos de sempre do
    /// <see cref="EstadoJogo"/>; aqui ficam só os outros (Id 1 a 3). Sem rede, a lista fica vazia.
    /// </summary>
    [Serializable]
    public class DadosJogador
    {
        public int id;
        public string nome = "";
        public float vida = 100f;
        public float fome = 100f;
        public float sede = 100f;
        /// <summary>"jangada", "mundo" ou o id de uma plataforma, como em EstadoJogo.plataformaJogador.</summary>
        public string plataforma = "jangada";
        /// <summary>Posição no espaço da plataforma (quando está em cima de uma).</summary>
        public Vector3 posicaoLocal;
        /// <summary>Posição absoluta (origem flutuante somada) quando está no mundo.</summary>
        public double x;
        public double z;
        public float altura;
        public float olhar;
        public List<EspacoItem> mochila = new List<EspacoItem>();
        public List<PilhaItem> bolsaChave = new List<PilhaItem>();
        public List<PilhaItem> sobras = new List<PilhaItem>();
        public int espacosExtras;
        public DadosEquipamento equipamento = new DadosEquipamento();
    }

    /// <summary>Andamento da campanha em atos (save v4; usado a partir da V2-01).</summary>
    [Serializable]
    public class DadosCampanha
    {
        /// <summary>Ato atual, de 1 a 5. 0 = ainda não calculado (saves até a v3: sai do nível e das ilhas visitadas).</summary>
        public int ato;
        public List<MarcoCampanha> marcos = new List<MarcoCampanha>();
    }

    /// <summary>Marco garantido que já aconteceu e o tempo de jogo, em segundos.</summary>
    [Serializable]
    public struct MarcoCampanha
    {
        public string id;
        public double tempo;
    }

    /// <summary>Um tubarão (save v4; usado a partir da V2-03).</summary>
    [Serializable]
    public class DadosTubarao
    {
        public string especie = "comum";
        /// <summary>Vida que resta; negativo = cheia.</summary>
        public float vida = -1f;
        /// <summary>Tempo de jogo em que volta; negativo = está vivo.</summary>
        public double renasceEm = -1d;
    }
}

using System;
using System.Collections.Generic;
using UnityEngine;

namespace Jogo.Core
{
    /// <summary>
    /// Tudo que precisa ser lembrado entre uma partida e outra, em dados puros.
    /// É salvo como JSON pelo <see cref="Partida"/>.
    /// </summary>
    [Serializable]
    public class EstadoJogo
    {
        /// <summary>Versão do formato do save (ver ArmazemSave.VersaoAtual e a migração lá).</summary>
        public int versao = 2;
        public float tempoDeJogo;
        public float tempoOndas;

        /// <summary>Hora do dia de 0 a 1 (0 = meia-noite, 0,25 = amanhecer, 0,5 = meio-dia, 0,75 = pôr do sol).</summary>
        public float horaDoDia = 0.3f;

        [Header("Jangada")]
        public DadosJangada jangada = new DadosJangada();
        public Vector3 posicaoJangada;
        public float rumoJangada;
        public bool ancorada;

        [Header("Jogador")]
        public List<PilhaItem> inventario = new List<PilhaItem>();
        public float vida = 100f;
        public float fome = 100f;
        public float sede = 100f;
        public bool jogadorNaJangada = true;
        public Vector3 posicaoJogadorLocal;
        public Vector3 posicaoJogadorMundo;
        public float olharJogador;

        [Header("Cama (ponto de renascer)")]
        public bool temCama;
        public int camaX;
        public int camaZ;

        [Header("Mundo")]
        public bool ilhaPosicionada;
        public Vector3 posicaoIlha;
        public List<string> coletadosNaIlha = new List<string>();
        public bool chegouNaIlha;
        public float proximoAtaqueTubarao = -1f;

        /// <summary>Tempo de jogo em que o tubarão morto volta. Negativo = o tubarão está vivo.</summary>
        public float tubaraoRenasceEm = -1f;

        [Header("Estatísticas (para o teste de aceite)")]
        public int itensColetados;
        public int ataquesRepelidos;
    }

    /// <summary>Uma quantidade de um item, para salvar o inventário.</summary>
    [Serializable]
    public struct PilhaItem
    {
        public string id;
        public int quantidade;

        public PilhaItem(string id, int quantidade)
        {
            this.id = id;
            this.quantidade = quantidade;
        }
    }
}

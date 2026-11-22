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
        // Posições salvas são relativas a esta origem. Ausente em saves antigos = zero.
        public double origemMundoX;
        public double origemMundoZ;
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

    /// <summary>Contas puras da origem horizontal, sem dependência da cena ou do assembly Jogo.</summary>
    public struct OrigemMundo
    {
        public double x;
        public double z;

        public void Acumular(Vector3 deslocamento)
        {
            // O mundo anda por -D; sua origem absoluta avança por +D. Y não muda.
            x -= deslocamento.x;
            z -= deslocamento.z;
        }

        public void ParaAbsoluta(Vector3 posicao, out double absolutoX, out double absolutoZ)
        {
            absolutoX = x + posicao.x;
            absolutoZ = z + posicao.z;
        }

        public Vector3 ParaUnity(double absolutoX, double absolutoZ, float altura)
        {
            // Subtrai em double ANTES de converter: preserva detalhes perto da origem local.
            return new Vector3((float)(absolutoX - x), altura, (float)(absolutoZ - z));
        }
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

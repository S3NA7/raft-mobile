using System.Collections.Generic;
using Jogo.Combate;
using Jogo.Core;
using UnityEngine;
namespace Jogo.Construcao
{
    public partial class Jangada
    {
        private readonly Dictionary<Vector2Int, EstadoVida> vidasFundacoes = new Dictionary<Vector2Int, EstadoVida>();
        public EstadoVida VidaDaFundacao(Vector2Int celula)
        {
            if (vidasFundacoes.TryGetValue(celula, out var vida)) return vida;
            var dadosCelula = dados.Celula(celula.x, celula.y);
            if (dadosCelula == null) return null;
            vida = new EstadoVida(Balanceamento.Atual.vidaMaximaFundacao, dadosCelula.vida, Faccao.Jangada);
            vidasFundacoes.Add(celula, vida);
            // Inscrições feitas uma vez por peça, nunca por quadro.
            vida.Mudou += valor => { dadosCelula.vida = valor; NotificarVisualFundacaoMudou(celula); };
            vida.Morreu += dano =>
            {
                if (dados.celulas.Count <= 1) vida.Restaurar(1f);
                else RemoverFundacao(celula);
            };
            return vida;
        }
    }
}

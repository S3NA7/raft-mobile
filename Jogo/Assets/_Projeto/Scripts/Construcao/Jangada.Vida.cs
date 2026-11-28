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
                // A fundação do Farol de Resgate não cai: o núcleo é único e perdê-lo travaria o final
                // (provar-final.ps1: o navio da prova final derrubava a estação).
                if (dados.celulas.Count <= 1 || EstacaoProtegida(celula)) vida.Restaurar(1f);
                else RemoverFundacao(celula);
            };
            return vida;
        }

        /// <summary>Estações que nunca podem ser perdidas por dano (hoje só o Farol de Resgate).</summary>
        private bool EstacaoProtegida(Vector2Int celula)
        {
            DadosEstacao e = dados.Estacao(celula.x, celula.y);
            return e != null && e.tipo == "farol";
        }
    }
}

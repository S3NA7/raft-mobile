using Jogo.Core;
using NUnit.Framework;
using UnityEngine;

namespace Jogo.Testes
{
    /// <summary>
    /// Save ida e volta: o estado do jogo vira JSON e volta igual (o mesmo JsonUtility que a
    /// Partida usa). A versão 2 do save (C0-11) ganha testes próprios.
    /// </summary>
    public class SaveTestes
    {
        private static EstadoJogo EstadoDeExemplo()
        {
            var estado = new EstadoJogo
            {
                tempoDeJogo = 1234.5f,
                horaDoDia = 0.77f,
                posicaoJangada = new Vector3(10f, 0f, -4f),
                rumoJangada = 33f,
                ancorada = true,
                vida = 42f,
                fome = 55f,
                sede = 12.5f,
                jogadorNaJangada = false,
                posicaoJogadorMundo = new Vector3(1f, 2f, 3f),
                olharJogador = 90f,
                temCama = true,
                camaX = 1,
                camaZ = -1,
                ilhaPosicionada = true,
                posicaoIlha = new Vector3(300f, 0f, 24f),
                proximoAtaqueTubarao = 600f,
                tubaraoRenasceEm = 900f,
                itensColetados = 17,
                ataquesRepelidos = 2,
            };
            estado.jangada.celulas.Add(new CelulaJangada(0, 0, "fundacao") { vida = 80f });
            estado.jangada.celulas.Add(new CelulaJangada(1, 0, "fundacao"));
            estado.jangada.pecas.Add(new PecaConstruida(TiposPeca.MeiaParede, 0, 0, 0, 1) { id = estado.jangada.NovoId() });
            estado.inventario.Add(new PilhaItem("tabua", 5));
            estado.inventario.Add(new PilhaItem("corda", 2));
            estado.coletadosNaIlha.Add("coco_1");
            return estado;
        }

        [Test]
        public void EstadoJogo_IdaEVoltaPeloJson_FicaIgual()
        {
            EstadoJogo original = EstadoDeExemplo();
            EstadoJogo carregado = JsonUtility.FromJson<EstadoJogo>(JsonUtility.ToJson(original));

            Assert.AreEqual(original.tempoDeJogo, carregado.tempoDeJogo);
            Assert.AreEqual(original.horaDoDia, carregado.horaDoDia);
            Assert.AreEqual(original.posicaoJangada, carregado.posicaoJangada);
            Assert.AreEqual(original.rumoJangada, carregado.rumoJangada);
            Assert.AreEqual(original.ancorada, carregado.ancorada);
            Assert.AreEqual(original.vida, carregado.vida);
            Assert.AreEqual(original.fome, carregado.fome);
            Assert.AreEqual(original.sede, carregado.sede);
            Assert.AreEqual(original.jogadorNaJangada, carregado.jogadorNaJangada);
            Assert.AreEqual(original.posicaoJogadorMundo, carregado.posicaoJogadorMundo);
            Assert.AreEqual(original.temCama, carregado.temCama);
            Assert.AreEqual(original.camaX, carregado.camaX);
            Assert.AreEqual(original.camaZ, carregado.camaZ);
            Assert.AreEqual(original.posicaoIlha, carregado.posicaoIlha);
            Assert.AreEqual(original.proximoAtaqueTubarao, carregado.proximoAtaqueTubarao);
            Assert.AreEqual(original.tubaraoRenasceEm, carregado.tubaraoRenasceEm);
            Assert.AreEqual(original.itensColetados, carregado.itensColetados);
            Assert.AreEqual(original.ataquesRepelidos, carregado.ataquesRepelidos);

            Assert.AreEqual(2, carregado.jangada.celulas.Count);
            Assert.AreEqual(80f, carregado.jangada.Celula(0, 0).vida);
            Assert.IsNotNull(carregado.jangada.PecaNaBorda(0, 0, 0, 1));
            Assert.AreEqual(2, carregado.inventario.Count);
            Assert.AreEqual("tabua", carregado.inventario[0].id);
            Assert.AreEqual(5, carregado.inventario[0].quantidade);
            CollectionAssert.AreEqual(original.coletadosNaIlha, carregado.coletadosNaIlha);
        }

        [Test]
        public void SaveAntigo_SemCamposNovos_UsaOsValoresPadrao()
        {
            // Um save de antes do campo tubaraoRenasceEm existir: o tubarão tem que nascer vivo.
            EstadoJogo carregado = JsonUtility.FromJson<EstadoJogo>("{\"versao\":1,\"vida\":50}");
            Assert.AreEqual(50f, carregado.vida);
            Assert.Less(carregado.tubaraoRenasceEm, 0f, "Sem o campo, o tubarão deve estar vivo (-1).");
            Assert.AreEqual(-1f, carregado.proximoAtaqueTubarao);
        }
    }
}

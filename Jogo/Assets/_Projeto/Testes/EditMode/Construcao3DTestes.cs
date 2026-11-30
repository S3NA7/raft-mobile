using System;
using System.Collections.Generic;
using System.Diagnostics;
using Jogo.Core;
using NUnit.Framework;
using UnityEngine;

namespace Jogo.Testes
{
    public sealed class Construcao3DTestes
    {
        private MapaConstrucao mapa;

        [SetUp]
        public void Preparar()
        {
            mapa = new MapaConstrucao(new DadosJangada());
            Fundacao(0, 0);
        }

        private void Fundacao(int x, int z)
        {
            mapa.Dados.celulas.Add(new CelulaJangada(x, z, "fundacao"));
            mapa.AvisarFundacao(x, z, true);
        }

        private PecaConstruida Por(string tipo, int x = 0, int a = 0, int z = 0, int lado = 0, int giro = 0)
        {
            var lugar = new LugarPeca(tipo, x, a, z, lado, giro);
            Assert.That(LogicaConstrucao3D.Validar(mapa, lugar), Is.EqualTo(MotivoConstrucao.Pode),
                "Peça inválida na montagem: " + tipo + " (" + x + ", " + a + ", " + z + ", " + lado + ")");
            return mapa.Adicionar(lugar);
        }

        private void Motivo(string tipo, int x, int a, int z, MotivoConstrucao motivo, int lado = 0, int giro = 0)
        {
            Assert.That(LogicaConstrucao3D.Validar(mapa, new LugarPeca(tipo, x, a, z, lado, giro)), Is.EqualTo(motivo));
        }

        [TestCase(0, 0, 0)] [TestCase(0, 0, 1)]
        [TestCase(1, 0, 0)] [TestCase(1, 1, 0)]
        [TestCase(2, 0, 0)] [TestCase(2, 1, 0)] [TestCase(2, 0, 1)] [TestCase(2, 1, 1)]
        public void PilarAceitaCadaPisoVizinho(int lado, int x, int z)
        {
            mapa = new MapaConstrucao(new DadosJangada());
            Motivo(TiposPeca.Pilar, 0, 0, 0, MotivoConstrucao.SemPiso, lado);
            Fundacao(x, z);
            Por(TiposPeca.Pilar, lado: lado);
        }

        [TestCase(TiposPeca.Parede)] [TestCase(TiposPeca.Janela)] [TestCase(TiposPeca.Porta)]
        [TestCase(TiposPeca.MeiaParede)] [TestCase(TiposPeca.Cerca)]
        public void BordasPrecisamDePisoECompartilhamEncaixe(string tipo)
        {
            Motivo(tipo, 0, 1, 0, MotivoConstrucao.SemPiso);
            Por(tipo, z: -1);
            Motivo(TiposPeca.Pilar, 0, 0, -1, MotivoConstrucao.Ocupado);
            Motivo(TiposPeca.Parede, 0, 0, -1, MotivoConstrucao.Ocupado);
            Por(TiposPeca.Pilar, z: -1, lado: 2);
            Por(tipo, x: -1, lado: 1);
        }

        [TestCase(0, 0, 0)] [TestCase(0, -1, 0)]
        [TestCase(0, 0, 1)] [TestCase(-1, 0, 1)]
        [TestCase(0, 0, 2)] [TestCase(-1, 0, 2)] [TestCase(0, -1, 2)] [TestCase(-1, -1, 2)]
        public void PisoAceitaCadaUmaDasOitoPosicoesDePilar(int x, int z, int lado)
        {
            Motivo(TiposPeca.Piso, 0, 1, 0, MotivoConstrucao.SemApoio);
            Por(TiposPeca.Pilar, x, 0, z, lado);
            Por(TiposPeca.Piso, a: 1);
        }

        [TestCase(TiposPeca.Parede, MotivoConstrucao.Pode)]
        [TestCase(TiposPeca.Janela, MotivoConstrucao.Pode)]
        [TestCase(TiposPeca.Porta, MotivoConstrucao.Pode)]
        [TestCase(TiposPeca.MeiaParede, MotivoConstrucao.SemApoio)]
        [TestCase(TiposPeca.Cerca, MotivoConstrucao.SemApoio)]
        public void SoParedeInteiraSustentaSuperficie(string tipo, MotivoConstrucao esperado)
        {
            Por(tipo).aberta = true;
            Motivo(TiposPeca.Piso, 0, 1, 0, esperado);
            Motivo(TiposPeca.Telhado, 0, 1, 0, esperado);
            Motivo(TiposPeca.TelhadoInclinado, 0, 1, 0, esperado);
        }

        [TestCase(TiposPeca.Telhado)] [TestCase(TiposPeca.TelhadoInclinado)]
        public void TelhadoSoAvancaDoisPassosPorOutrosTelhados(string tipo)
        {
            Motivo(tipo, 0, 1, 0, MotivoConstrucao.SemApoio);
            Por(TiposPeca.Pilar);
            Por(tipo, a: 1);
            Por(tipo, x: 1, a: 1);
            Por(tipo, x: 2, a: 1);
            Motivo(tipo, 3, 1, 0, MotivoConstrucao.SemApoio);
            Motivo(TiposPeca.Piso, 1, 1, 0, MotivoConstrucao.Ocupado);
            Assert.That(mapa.TemPiso(0, 1, 0), Is.False);
            Motivo(TiposPeca.Parede, 0, 1, 0, MotivoConstrucao.SemPiso);
            Assert.That(LogicaConstrucao3D.ValidarEstacao(mapa, 0, 1, 0), Is.EqualTo(MotivoConstrucao.SemPiso));
        }

        [Test]
        public void PisoNaoTransmiteApoioHorizontalDeTelhado()
        {
            Por(TiposPeca.Pilar);
            Por(TiposPeca.Piso, a: 1);
            Motivo(TiposPeca.Telhado, 1, 1, 0, MotivoConstrucao.SemApoio);
        }

        [TestCase(TiposPeca.Escada)] [TestCase(TiposPeca.EscadaMao)]
        public void EscadaExigePisoEImpedeSuperficieAcima(string tipo)
        {
            Motivo(tipo, 1, 0, 0, MotivoConstrucao.SemPiso);
            Por(tipo);
            Motivo(TiposPeca.Escada, 0, 0, 0, MotivoConstrucao.Ocupado);
            Motivo(TiposPeca.EscadaMao, 0, 0, 0, MotivoConstrucao.Ocupado);
            Motivo(TiposPeca.Piso, 0, 1, 0, MotivoConstrucao.SemEspaco);
            Motivo(TiposPeca.Telhado, 0, 1, 0, MotivoConstrucao.SemEspaco);
            Motivo(TiposPeca.TelhadoInclinado, 0, 1, 0, MotivoConstrucao.SemEspaco);
            Assert.That(LogicaConstrucao3D.ValidarEstacao(mapa, 0, 0, 0), Is.EqualTo(MotivoConstrucao.Ocupado));
        }

        [TestCase(TiposPeca.Piso)] [TestCase(TiposPeca.Telhado)] [TestCase(TiposPeca.TelhadoInclinado)]
        public void SuperficieImpedeEscadaEmbaixo(string tipo)
        {
            Por(TiposPeca.Pilar);
            Por(tipo, a: 1);
            Motivo(TiposPeca.Escada, 0, 0, 0, MotivoConstrucao.SemEspaco);
            Motivo(TiposPeca.EscadaMao, 0, 0, 0, MotivoConstrucao.SemEspaco);
        }

        [Test]
        public void EstacaoExigePisoEImpedeOutraEstacaoOuEscada()
        {
            Assert.That(LogicaConstrucao3D.ValidarEstacao(mapa, 0, 0, 0), Is.EqualTo(MotivoConstrucao.Pode));
            Assert.That(LogicaConstrucao3D.ValidarEstacao(mapa, 0, 1, 0), Is.EqualTo(MotivoConstrucao.SemPiso));
            mapa.AvisarEstacao(0, 0, 0, true);
            Assert.That(LogicaConstrucao3D.ValidarEstacao(mapa, 0, 0, 0), Is.EqualTo(MotivoConstrucao.Ocupado));
            Motivo(TiposPeca.Escada, 0, 0, 0, MotivoConstrucao.Ocupado);
            Motivo(TiposPeca.EscadaMao, 0, 0, 0, MotivoConstrucao.Ocupado);
            mapa.AvisarEstacao(0, 0, 0, false);
            Por(TiposPeca.Pilar);
            Por(TiposPeca.Piso, a: 1);
            Assert.That(LogicaConstrucao3D.ValidarEstacao(mapa, 0, 1, 0), Is.EqualTo(MotivoConstrucao.Pode));
        }

        [Test]
        public void LimiteIncluiCelulasNegativasPecasEAsDuasDimensoes()
        {
            mapa = new MapaConstrucao(new DadosJangada());
            for (int x = -1; x <= 10; x++)
                for (int z = -1; z <= 10; z++) Fundacao(x, z);
            Assert.That(LogicaConstrucao3D.ValidarFundacao(mapa, 11, 0), Is.EqualTo(MotivoConstrucao.ForaDoLimite));
            Assert.That(LogicaConstrucao3D.ValidarFundacao(mapa, 0, 11), Is.EqualTo(MotivoConstrucao.ForaDoLimite));
            Assert.That(LogicaConstrucao3D.ValidarFundacao(mapa, -2, 0), Is.EqualTo(MotivoConstrucao.ForaDoLimite));
            Motivo(TiposPeca.Pilar, 11, 0, 0, MotivoConstrucao.ForaDoLimite);
            // A forma canônica das bordas oeste/sul não aumenta a largura física.
            Por(TiposPeca.Parede, x: -2, z: 0, lado: 1);
            Por(TiposPeca.Parede, x: 0, z: -2);
            Por(TiposPeca.Pilar, x: -2, z: -2, lado: 2);
            mapa.AvisarFundacao(10, 10, false);
            Assert.That(LogicaConstrucao3D.ValidarFundacao(mapa, 10, 10), Is.EqualTo(MotivoConstrucao.Pode));
            mapa = new MapaConstrucao(new DadosJangada());
            Fundacao(0, 0);
            mapa.Adicionar(new LugarPeca(TiposPeca.Piso, 11, 1, 0));
            Assert.That(LogicaConstrucao3D.ValidarFundacao(mapa, -1, 0), Is.EqualTo(MotivoConstrucao.ForaDoLimite));
        }

        [Test]
        public void FundacaoNovaPrecisaDeVizinhaDeLado()
        {
            Assert.That(LogicaConstrucao3D.ValidarFundacao(mapa, 0, 0), Is.EqualTo(MotivoConstrucao.Ocupado));
            Assert.That(LogicaConstrucao3D.ValidarFundacao(mapa, -1, 0), Is.EqualTo(MotivoConstrucao.Pode));
            Assert.That(LogicaConstrucao3D.ValidarFundacao(mapa, 1, 1), Is.EqualTo(MotivoConstrucao.SemApoio));
        }

        [TestCase(TiposPeca.Piso, 0)] [TestCase(TiposPeca.Piso, 3)]
        [TestCase(TiposPeca.Telhado, 0)] [TestCase(TiposPeca.Telhado, 4)]
        [TestCase(TiposPeca.Pilar, -1)] [TestCase(TiposPeca.Pilar, 3)]
        [TestCase(TiposPeca.Parede, 3)] [TestCase(TiposPeca.Escada, 2)] [TestCase(TiposPeca.EscadaMao, 2)]
        public void RejeitaNiveisForaDosTresAndares(string tipo, int a) => Motivo(tipo, 0, a, 0, MotivoConstrucao.ForaDoLimite);

        [Test]
        public void RejeitaTipoLadoEGiroInvalidos()
        {
            Motivo("desconhecido", 0, 0, 0, MotivoConstrucao.ForaDoLimite);
            Motivo(TiposPeca.Parede, 0, 0, 0, MotivoConstrucao.ForaDoLimite, 2);
            Motivo(TiposPeca.Pilar, 0, 0, 0, MotivoConstrucao.ForaDoLimite, 3);
            Motivo(TiposPeca.Escada, 0, 0, 0, MotivoConstrucao.ForaDoLimite, giro: 4);
        }

        [Test]
        public void IndiceMantemPrimeiraPecaConflitanteEPromoveDepoisDaRemocao()
        {
            PecaConstruida primeira = Por(TiposPeca.Parede);
            PecaConstruida segunda = mapa.Adicionar(new LugarPeca(TiposPeca.Pilar, 0, 0, 0));
            mapa.Reconstruir();
            Assert.That(mapa.Borda(0, 0, 0, 0), Is.SameAs(primeira));
            Assert.That(mapa.Pilar(0, 0, 0, 0), Is.Null);
            Assert.That(mapa.Remover(primeira.id), Is.SameAs(primeira));
            Assert.That(mapa.Pilar(0, 0, 0, 0), Is.SameAs(segunda));
            Assert.That(mapa.Remover(primeira.id), Is.Null);
            mapa.Dados.proximoId = segunda.id;
            Assert.That(Por(TiposPeca.Pilar, lado: 2).id, Is.Not.EqualTo(segunda.id));
        }

        [Test]
        public void IndiceNaoConfundeCoordenadasNegativasNiveisELados()
        {
            Fundacao(-1, -1);
            PecaConstruida p = Por(TiposPeca.Pilar, -1, 0, -1, 2);
            Assert.That(mapa.Pilar(-1, 0, -1, 2), Is.SameAs(p));
            Assert.That(mapa.Pilar(0, 0, 0, 2), Is.Null);
            Assert.That(mapa.Pilar(-1, 1, -1, 2), Is.Null);
            Assert.That(mapa.Pilar(-1, 0, -1, 0), Is.Null);
            mapa.AvisarEstacao(-1, 2, -1, true);
            Assert.That(mapa.TemEstacao(-1, 2, -1), Is.True);
            Assert.That(mapa.TemEstacao(-1, 0, -1), Is.False);
        }

        [TestCase(TiposPeca.Piso, TiposPeca.Telhado, 1)]
        [TestCase(TiposPeca.Escada, TiposPeca.EscadaMao, 0)]
        public void SaveComEncaixesDuplicadosMantemPrimeiro(string primeiro, string segundo, int a)
        {
            PecaConstruida p = mapa.Adicionar(new LugarPeca(primeiro, -1, a, -1));
            PecaConstruida q = mapa.Adicionar(new LugarPeca(segundo, -1, a, -1));
            mapa.Reconstruir();
            Assert.That(a == 1 ? mapa.Superficie(-1, a, -1) : mapa.Escada(-1, a, -1), Is.SameAs(p));
            mapa.Remover(q.id);
            Assert.That(a == 1 ? mapa.Superficie(-1, a, -1) : mapa.Escada(-1, a, -1), Is.SameAs(p));
        }

        [TestCase(TiposPeca.Pilar, 0, -0.75f, 0f, 0f)]
        [TestCase(TiposPeca.Pilar, 1, 0f, -0.75f, 90f)]
        [TestCase(TiposPeca.Pilar, 2, 0f, 0f, 0f)]
        [TestCase(TiposPeca.Parede, 0, -0.75f, 0f, 0f)]
        [TestCase(TiposPeca.Parede, 1, 0f, -0.75f, 90f)]
        [TestCase(TiposPeca.Piso, 0, -0.75f, -0.75f, 0f)]
        public void CentroRespeitaPivoECoordenadasNegativas(string tipo, int lado, float x, float z, float angulo)
        {
            LogicaConstrucao3D.Centro(new LugarPeca(tipo, -1, 1, -1, lado), out Vector3 centro, out float giro);
            Assert.That(centro.x, Is.EqualTo(x).Within(0.001f));
            Assert.That(centro.y, Is.EqualTo(2.4f).Within(0.001f));
            Assert.That(centro.z, Is.EqualTo(z).Within(0.001f));
            Assert.That(giro, Is.EqualTo(angulo));
        }

        private List<int> Torre(out PecaConstruida basePilar)
        {
            basePilar = Por(TiposPeca.Pilar);
            var ids = new List<int>();
            ids.Add(Por(TiposPeca.Piso, a: 1).id);
            ids.Add(Por(TiposPeca.Parede, a: 1).id);
            ids.Add(Por(TiposPeca.Piso, a: 2).id);
            ids.Add(Por(TiposPeca.Janela, a: 2).id);
            ids.Add(Por(TiposPeca.Telhado, a: 3).id);
            return ids;
        }

        [Test]
        public void CascataTresAndaresNaoMudaDadosNemIndice()
        {
            List<int> esperados = Torre(out PecaConstruida pilar);
            var saida = new List<int> { -123 };
            LogicaConstrucao3D.QuemCai(mapa, pilar.id, saida);
            Assert.That(saida, Is.EquivalentTo(esperados));
            Assert.That(mapa.Dados.pecas.Count, Is.EqualTo(6));
            Assert.That(mapa.Pilar(0, 0, 0, 0), Is.SameAs(pilar));
            Assert.That(mapa.TemPiso(0, 2, 0), Is.True);
            LogicaConstrucao3D.QuemCai(mapa, -123, saida);
            Assert.That(saida, Is.Empty);
        }

        [Test]
        public void TirarUmDeDoisApoiosNaoDerrubaNada()
        {
            Torre(out PecaConstruida pilar);
            Por(TiposPeca.Pilar, lado: 1);
            var saida = new List<int>();
            LogicaConstrucao3D.QuemCai(mapa, pilar.id, saida);
            Assert.That(saida, Is.Empty);
        }

        [Test]
        public void TelhadosCaemJuntosSemApoioCircular()
        {
            PecaConstruida pilar = Por(TiposPeca.Pilar);
            var esperados = new List<int>();
            esperados.Add(Por(TiposPeca.Telhado, a: 1).id);
            esperados.Add(Por(TiposPeca.TelhadoInclinado, x: 1, a: 1).id);
            esperados.Add(Por(TiposPeca.Telhado, x: 2, a: 1).id);
            esperados.Add(Por(TiposPeca.Telhado, a: 1, z: 1).id);
            esperados.Add(Por(TiposPeca.Telhado, x: 1, a: 1, z: 1).id);
            var saida = new List<int>();
            LogicaConstrucao3D.QuemCai(mapa, pilar.id, saida);
            Assert.That(saida, Is.EquivalentTo(esperados));
        }

        [Test]
        public void RomperCaminhoDeTelhadoDerrubaAParteDesconectada()
        {
            Por(TiposPeca.Pilar);
            Por(TiposPeca.Telhado, a: 1);
            PecaConstruida meio = Por(TiposPeca.Telhado, x: 1, a: 1);
            PecaConstruida ponta = Por(TiposPeca.Telhado, x: 2, a: 1);
            var saida = new List<int>();
            LogicaConstrucao3D.QuemCai(mapa, meio.id, saida);
            Assert.That(saida, Is.EquivalentTo(new[] { ponta.id }));
        }

        [Test]
        public void FundacaoMordidaDerrubaTorreMasVizinhaPodeSustentarPilar()
        {
            List<int> esperados = Torre(out PecaConstruida pilar);
            esperados.Add(pilar.id);
            var saida = new List<int>();
            LogicaConstrucao3D.QuemCaiSemFundacao(mapa, 0, 0, saida);
            Assert.That(saida, Is.EquivalentTo(esperados));
            Assert.That(mapa.TemPiso(0, 0, 0), Is.True);
            Fundacao(0, 1);
            LogicaConstrucao3D.QuemCaiSemFundacao(mapa, 0, 0, saida);
            Assert.That(saida, Is.Empty);
        }

        [Test]
        public void MiraPrefereValidoMesmoComInvalidoMaisAlinhado()
        {
            Assert.That(LogicaConstrucao3D.Mirar(mapa, TiposPeca.Parede, 0, new Vector3(2.25f, 1.2f, 0.1f),
                Vector3.forward, 2f, out LugarPeca lugar, out MotivoConstrucao motivo), Is.True);
            Assert.That(motivo, Is.EqualTo(MotivoConstrucao.Pode));
            Assert.That(lugar.x, Is.Zero);
            Assert.That(lugar.z, Is.Zero);
            Assert.That(lugar.lado, Is.EqualTo(1));
        }

        [Test]
        public void MiraMostraMotivoDoInvalidoMaisPerto()
        {
            Assert.That(LogicaConstrucao3D.Mirar(mapa, TiposPeca.Piso, 0, new Vector3(0.75f, 4f, 0.75f),
                Vector3.down, 4f, out LugarPeca lugar, out MotivoConstrucao motivo), Is.True);
            Assert.That(motivo, Is.EqualTo(MotivoConstrucao.SemApoio));
            Assert.That(lugar.x, Is.Zero);
            Assert.That(lugar.z, Is.Zero);
            Assert.That(lugar.andar, Is.EqualTo(1));
        }

        [TestCase(0)] [TestCase(1)] [TestCase(2)] [TestCase(3)]
        public void MiraPreservaGiroECelulaNegativa(int giro)
        {
            mapa = new MapaConstrucao(new DadosJangada());
            Fundacao(-1, -1);
            Assert.That(LogicaConstrucao3D.Mirar(mapa, TiposPeca.Escada, giro, new Vector3(-0.75f, 4f, -0.75f),
                Vector3.down, 4f, out LugarPeca lugar, out MotivoConstrucao motivo), Is.True);
            Assert.That(motivo, Is.EqualTo(MotivoConstrucao.Pode));
            Assert.That(lugar.x, Is.EqualTo(-1));
            Assert.That(lugar.z, Is.EqualTo(-1));
            Assert.That(lugar.giro, Is.EqualTo(giro));
        }

        [TestCase(0)] [TestCase(1)] [TestCase(2)]
        public void MiraEscolheAndarCorretoEBordaCanonica(int a)
        {
            Torre(out _);
            Assert.That(LogicaConstrucao3D.Mirar(mapa, TiposPeca.Parede, 0, new Vector3(0.75f, a * 2.4f + 1.2f, -0.5f),
                Vector3.forward, 2f, out LugarPeca lugar, out MotivoConstrucao motivo), Is.True);
            Assert.That(motivo, Is.EqualTo(MotivoConstrucao.Pode));
            Assert.That(lugar.andar, Is.EqualTo(a));
            Assert.That(lugar.z, Is.EqualTo(-1));
            Assert.That(lugar.lado, Is.Zero);
        }

        [Test]
        public void MiraTelhadoNoNivelTresERecusaRaioVazio()
        {
            Torre(out _);
            Assert.That(LogicaConstrucao3D.Mirar(mapa, TiposPeca.Telhado, 0, new Vector3(0.75f, 9f, 2.25f),
                Vector3.down, 3f, out LugarPeca lugar, out MotivoConstrucao motivo), Is.True);
            Assert.That(lugar.andar, Is.EqualTo(3));
            Assert.That(motivo, Is.EqualTo(MotivoConstrucao.Pode));
            Assert.That(LogicaConstrucao3D.Mirar(mapa, TiposPeca.Pilar, 0, Vector3.zero, Vector3.zero, 5f, out _, out _), Is.False);
            Assert.That(LogicaConstrucao3D.Mirar(mapa, TiposPeca.Pilar, 0, new Vector3(100f, 100f, 100f), Vector3.up, 5f, out _, out _), Is.False);
        }

        [Test]
        public void MirarPecaPegaPrimeiraIntersecaoENaoPassaDoAlcance()
        {
            PecaConstruida frente = Por(TiposPeca.Parede, z: -1);
            Por(TiposPeca.Parede);
            Vector3 origem = new Vector3(0.75f, 1f, -1f);
            Assert.That(LogicaConstrucao3D.MirarPeca(mapa, origem, Vector3.forward, 5f, out int id), Is.True);
            Assert.That(id, Is.EqualTo(frente.id));
            Assert.That(LogicaConstrucao3D.MirarPeca(mapa, origem, Vector3.forward, 0.5f, out _), Is.False);
            Assert.That(LogicaConstrucao3D.MirarPeca(mapa, origem, Vector3.zero, 5f, out _), Is.False);
        }

        [Test]
        public void PisoNaoPuxaJogadorParaAndarDeCimaETetoTemEspessura()
        {
            Torre(out _);
            Assert.That(LogicaConstrucao3D.PisoEm(mapa, new Vector3(0.75f, 0f, 0.75f), 0.45f, out float h), Is.True);
            Assert.That(h, Is.Zero);
            LogicaConstrucao3D.PisoEm(mapa, new Vector3(0.75f, 1.9f, 0.75f), 0.45f, out h);
            Assert.That(h, Is.Zero);
            LogicaConstrucao3D.PisoEm(mapa, new Vector3(0.75f, 1.96f, 0.75f), 0.45f, out h);
            Assert.That(h, Is.EqualTo(2.4f).Within(0.001f));
            LogicaConstrucao3D.PisoEm(mapa, new Vector3(0.75f, -10f, 0.75f), 0.45f, out h);
            Assert.That(h, Is.Zero, "A fundação mantém a recuperação vinda da água.");
            Assert.That(LogicaConstrucao3D.TetoEm(mapa, new Vector3(0.75f, 1.8f, 0.75f), out h), Is.True);
            Assert.That(h, Is.EqualTo(2.2f).Within(0.001f));
            Assert.That(LogicaConstrucao3D.TetoEm(mapa, new Vector3(0.75f, 2.4f, 0.75f), out h), Is.True);
            Assert.That(h, Is.EqualTo(4.6f).Within(0.001f));
        }

        [TestCase(0.02f)] [TestCase(0.05f)] [TestCase(0.2f)] [TestCase(0.6f)]
        public void PassoInteiroNaoAtravessaParedeNemPilar(float passo)
        {
            PecaConstruida parede = Por(TiposPeca.Parede);
            Vector3 origem = new Vector3(0.75f, 0f, 1.5f - 0.25f - passo * 0.5f);
            Assert.That(LogicaConstrucao3D.Bloqueia(mapa, origem, Vector3.forward * passo, 0.25f), Is.True);
            Assert.That(LogicaConstrucao3D.Bloqueia(mapa, origem + Vector3.up * 2.4f, Vector3.forward * passo, 0.25f), Is.False);
            mapa.Remover(parede.id);
            Por(TiposPeca.Pilar, lado: 2);
            origem = new Vector3(1.5f - 0.37f - passo * 0.5f, 0f, 1.5f);
            Assert.That(LogicaConstrucao3D.Bloqueia(mapa, origem, Vector3.right * passo, 0.25f), Is.True);
        }

        [TestCase(TiposPeca.MeiaParede, 1.2f)] [TestCase(TiposPeca.Cerca, 0.85f)] [TestCase(TiposPeca.Parede, 2.4f)]
        public void BordaSoBloqueiaNaSuaFaixaDeAltura(string tipo, float altura)
        {
            Por(tipo);
            Vector3 origem = new Vector3(0.75f, altura - 0.01f, 1.2f);
            Assert.That(LogicaConstrucao3D.Bloqueia(mapa, origem, Vector3.forward * 0.6f, 0.25f), Is.True);
            origem.y = altura;
            Assert.That(LogicaConstrucao3D.Bloqueia(mapa, origem, Vector3.forward * 0.6f, 0.25f), Is.False);
            origem.y = -0.1f;
            Assert.That(LogicaConstrucao3D.Bloqueia(mapa, origem, Vector3.forward * 0.6f, 0.25f), Is.False);
        }

        [Test]
        public void PortaAbertaESaidaDeDentroNaoBloqueiam()
        {
            PecaConstruida porta = Por(TiposPeca.Porta);
            Assert.That(LogicaConstrucao3D.Bloqueia(mapa, new Vector3(0.75f, 0f, 1.2f), Vector3.forward * 0.6f, 0.25f), Is.True);
            porta.aberta = true;
            Assert.That(LogicaConstrucao3D.Bloqueia(mapa, new Vector3(0.75f, 0f, 1.2f), Vector3.forward * 0.6f, 0.25f), Is.False);
            porta.aberta = false;
            Assert.That(LogicaConstrucao3D.Bloqueia(mapa, new Vector3(0.75f, 0f, 1.5f), Vector3.forward * 0.6f, 0.25f), Is.False);
            Assert.That(LogicaConstrucao3D.Bloqueia(mapa, new Vector3(0.75f, 0f, 1.5f), Vector3.back * 0.6f, 0.25f), Is.False);
        }

        [TestCase(0)] [TestCase(1)] [TestCase(2)]
        public void ParedeDoAndarSoBloqueiaPassagemNesseAndar(int a)
        {
            Torre(out PecaConstruida pilar);
            // A torre tem a borda +Z em cada andar; substitui a base por parede.
            mapa.Remover(pilar.id);
            Por(TiposPeca.Parede);
            Vector3 origem = new Vector3(0.75f, a * 2.4f, 1.15f);
            Assert.That(LogicaConstrucao3D.Bloqueia(mapa, origem, Vector3.forward * 0.6f, 0.25f), Is.True);
            PecaConstruida parede = mapa.Borda(0, a, 0, 0);
            mapa.Remover(parede.id);
            Assert.That(LogicaConstrucao3D.Bloqueia(mapa, origem, Vector3.forward * 0.6f, 0.25f), Is.False);
        }

        [Test]
        public void PassoDiagonalECorpoPertoDaPontaNaoAtravessamParede()
        {
            Por(TiposPeca.Parede);
            Assert.That(LogicaConstrucao3D.Bloqueia(mapa, new Vector3(-0.2f, 0f, 1.2f),
                new Vector3(0.4f, 0f, 0.4f), 0.25f), Is.True);
            Assert.That(LogicaConstrucao3D.Bloqueia(mapa, new Vector3(-0.2f, 0f, 1.2f),
                Vector3.forward * 0.6f, 0.25f), Is.True);
            Assert.That(LogicaConstrucao3D.Bloqueia(mapa, new Vector3(-0.4f, 0f, 1.2f),
                Vector3.forward * 0.6f, 0.25f), Is.False);
        }

        [Test]
        public void FaltaDePisoNaoCriaChaoNoAr()
        {
            Assert.That(LogicaConstrucao3D.PisoEm(mapa, new Vector3(-0.1f, 0f, -0.1f), 0.45f, out _), Is.False);
            Assert.That(LogicaConstrucao3D.TetoEm(mapa, new Vector3(-0.1f, 0f, -0.1f), out _), Is.False);
        }

        private Vector3 Direcao(int giro) => giro == 0 ? Vector3.forward : giro == 1 ? Vector3.right : giro == 2 ? Vector3.back : Vector3.left;

        private void MontarEscada(int giro, int a, string tipo = TiposPeca.Escada)
        {
            Vector3 d = Direcao(giro);
            int x = (int)d.x, z = (int)d.z;
            Fundacao(x, z);
            Por(TiposPeca.Pilar, x, 0, z, 2);
            if (a == 1)
            {
                Por(TiposPeca.Pilar, lado: 2);
                Por(TiposPeca.Piso, a: 1);
                Por(TiposPeca.Piso, x, 1, z);
                Por(TiposPeca.Pilar, x, 1, z, 2);
            }
            Por(TiposPeca.Piso, x, a + 1, z);
            Por(tipo, a: a, giro: giro);
        }

        [TestCase(0, 0)] [TestCase(1, 0)] [TestCase(2, 0)] [TestCase(3, 0)]
        [TestCase(0, 1)] [TestCase(1, 1)] [TestCase(2, 1)] [TestCase(3, 1)]
        public void SobeEDesceEscadaInteiraSemQuedaOuTeleporte(int giro, int a)
        {
            MontarEscada(giro, a);
            Vector3 d = Direcao(giro), centro = new Vector3(0.75f, a * 2.4f, 0.75f);
            float y = a * 2.4f;
            for (int i = 0; i <= 32; i++)
            {
                float avanco = 0.001f + i * 0.05f;
                Vector3 pos = centro + d * (avanco - 0.75f);
                pos.y = y;
                Assert.That(LogicaConstrucao3D.Bloqueia(mapa, pos, d * 0.05f, 0.25f), Is.False, "Subida passo " + i);
                Assert.That(LogicaConstrucao3D.PisoEm(mapa, pos, 0.45f, out float h), Is.True);
                Assert.That(h, Is.EqualTo(a * 2.4f + Mathf.Clamp01(avanco / 1.5f) * 2.4f).Within(0.002f));
                Assert.That(Mathf.Abs(h - y), Is.LessThan(0.09f));
                y = h;
            }
            for (int i = 32; i >= 0; i--)
            {
                float avanco = 0.001f + i * 0.05f;
                Vector3 pos = centro + d * (avanco - 0.75f);
                pos.y = y;
                Assert.That(LogicaConstrucao3D.Bloqueia(mapa, pos, -d * 0.05f, 0.25f), Is.False, "Descida passo " + i);
                Assert.That(LogicaConstrucao3D.PisoEm(mapa, pos, 0.45f, out float h), Is.True);
                Assert.That(h, Is.EqualTo(a * 2.4f + Mathf.Clamp01(avanco / 1.5f) * 2.4f).Within(0.002f));
                Assert.That(Mathf.Abs(h - y), Is.LessThan(0.09f));
                y = h;
            }
        }

        [TestCase(0)] [TestCase(1)] [TestCase(2)] [TestCase(3)]
        public void EscadaBloqueiaLadoAltoMasLiberaEntradaBaixa(int giro)
        {
            Por(TiposPeca.Escada, giro: giro);
            Vector3 d = Direcao(giro), lateral = new Vector3(d.z, 0f, -d.x);
            Vector3 centro = new Vector3(0.75f, 0f, 0.75f);
            for (int i = 0; i < 4; i++)
            {
                float passo = i == 0 ? 0.02f : i == 1 ? 0.05f : i == 2 ? 0.2f : 0.6f;
                Vector3 origem = centro + d * 0.4f + lateral * (1f + passo * 0.5f);
                Assert.That(LogicaConstrucao3D.Bloqueia(mapa, origem, -lateral * passo, 0.25f), Is.True);
            }
            Assert.That(LogicaConstrucao3D.Bloqueia(mapa, centro - d * 0.85f, d * 0.2f, 0.25f), Is.False);
            Assert.That(LogicaConstrucao3D.Bloqueia(mapa, centro + d * 1.05f, -d * 0.6f, 0.25f), Is.True);
            Vector3 pe = centro - d * 0.7f + Vector3.up * 0.08f;
            Assert.That(LogicaConstrucao3D.Bloqueia(mapa, pe, d * 0.6f, 0.25f), Is.True,
                "Passo acima do degrau deve ser subdividido pela plataforma, sem atravessar a rampa.");
        }

        [TestCase(0, 0)] [TestCase(1, 0)] [TestCase(2, 0)] [TestCase(3, 0)]
        [TestCase(0, 1)] [TestCase(1, 1)] [TestCase(2, 1)] [TestCase(3, 1)]
        public void EscadaDeMaoAgarraNaBaseENoDesembarque(int giro, int a)
        {
            MontarEscada(giro, a, TiposPeca.EscadaMao);
            Vector3 d = Direcao(giro), centro = new Vector3(0.75f, a * 2.4f, 0.75f);
            Assert.That(LogicaConstrucao3D.EscadaDeMaoEm(mapa, centro + d * 0.5f, out PecaConstruida p, out Vector3 subir), Is.True);
            Assert.That(p.giro, Is.EqualTo(giro));
            Assert.That(subir, Is.EqualTo(d));
            Assert.That(LogicaConstrucao3D.EscadaDeMaoEm(mapa, centro + Vector3.up * 2.4f + d * 0.8f, out _, out _), Is.True);
            Assert.That(LogicaConstrucao3D.EscadaDeMaoEm(mapa, centro - d * 0.5f, out _, out _), Is.False);
            LogicaConstrucao3D.PisoEm(mapa, centro + d * 0.5f, 0.45f, out float h);
            Assert.That(h, Is.EqualTo(a * 2.4f).Within(0.001f), "Escada de mão não vira rampa invisível.");
        }

        [TestCase(0)] [TestCase(1)] [TestCase(2)] [TestCase(3)]
        public void TelhadoInclinadoTemPisoETetoNaAlturaCerta(int giro)
        {
            Por(TiposPeca.Pilar);
            Por(TiposPeca.TelhadoInclinado, a: 1, giro: giro);
            Vector3 pos = new Vector3(0.75f, 4f, 0.75f) + Direcao(giro) * 0.3f;
            LogicaConstrucao3D.PisoEm(mapa, pos, 0.45f, out float piso);
            Assert.That(piso, Is.EqualTo(3.24f).Within(0.001f));
            pos.y = 2f;
            Assert.That(LogicaConstrucao3D.TetoEm(mapa, pos, out float teto), Is.True);
            Assert.That(teto, Is.EqualTo(3.04f).Within(0.001f));
            Assert.That(LogicaConstrucao3D.MirarPeca(mapa, pos + Vector3.up * 3f, Vector3.down, 5f, out _), Is.True);
        }

        private void CasaCheia()
        {
            mapa = new MapaConstrucao(new DadosJangada());
            for (int x = -1; x <= 10; x++)
                for (int z = -1; z <= 10; z++) Fundacao(x, z);
            for (int a = 0; a < 3; a++)
            {
                for (int x = -1; x <= 10; x++)
                    for (int z = -1; z <= 10; z++)
                    {
                        Por(TiposPeca.Pilar, x, a, z, 2);
                        Por((x + z + 2) % 3 == 0 ? TiposPeca.Janela : (x + z + 2) % 3 == 1 ? TiposPeca.Porta : TiposPeca.Parede, x, a, z);
                        Por(TiposPeca.Cerca, x, a, z, 1);
                    }
                for (int x = -1; x <= 10; x++)
                    for (int z = -1; z <= 10; z++)
                        Por(a == 2 ? TiposPeca.Telhado : TiposPeca.Piso, x, a + 1, z);
            }
        }

        private void ConsultarCasa(int i)
        {
            int x = i % 12 - 1, z = i / 12 % 12 - 1, a = i % 3;
            var lugar = new LugarPeca(TiposPeca.Telhado, x, 3, z);
            Vector3 local = new Vector3((x + 0.5f) * 1.5f, a * 2.4f, (z + 0.5f) * 1.5f);
            LogicaConstrucao3D.Validar(mapa, lugar);
            LogicaConstrucao3D.Validar(mapa, new LugarPeca(TiposPeca.Parede, -2, a, z, 1));
            LogicaConstrucao3D.Mirar(mapa, TiposPeca.Pilar, i % 4, local + Vector3.up * 1.2f, Vector3.forward, 6f, out _, out _);
            LogicaConstrucao3D.PisoEm(mapa, local, 0.45f, out _);
            LogicaConstrucao3D.Bloqueia(mapa, local, Vector3.forward * 0.6f, 0.25f);
            LogicaConstrucao3D.TetoEm(mapa, local, out _);
        }

        [Test]
        public void Casa12Por12ComTresAndaresSoTemPecasValidasEConsultasSemLixo()
        {
            CasaCheia();
            Assert.That(mapa.Dados.pecas.Count, Is.EqualTo(1728));
            for (int i = 0; i < 1000; i++) ConsultarCasa(i);
            long antes = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 1000; i++) ConsultarCasa(i);
            long lixo = GC.GetAllocatedBytesForCurrentThread() - antes;
            Assert.That(lixo, Is.Zero, "Validar, Mirar, PisoEm, Bloqueia e TetoEm não devem alocar.");
            Vector3 origem = new Vector3(6.75f, 3.6f, 6.75f);
            long inicio = Stopwatch.GetTimestamp();
            for (int i = 0; i < 2000; i++)
                LogicaConstrucao3D.Mirar(mapa, TiposPeca.Pilar, i % 4, origem, Vector3.forward, 6f, out _, out _);
            double mediaMs = (Stopwatch.GetTimestamp() - inicio) * 1000.0 / Stopwatch.Frequency / 2000;
            TestContext.WriteLine("Mirar, casa 12×12×3, 1728 peças: média de " + mediaMs.ToString("F6") + " ms (EditMode; medir também no S24 FE).");
        }

        [Test]
        public void PrevisaoDeQuedaReutilizaBuffersDepoisDeAquecer()
        {
            Torre(out PecaConstruida pilar);
            var saida = new List<int>();
            for (int i = 0; i < 20; i++) LogicaConstrucao3D.QuemCai(mapa, pilar.id, saida);
            long antes = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 100; i++) LogicaConstrucao3D.QuemCai(mapa, pilar.id, saida);
            long lixo = GC.GetAllocatedBytesForCurrentThread() - antes;
            Assert.That(lixo, Is.Zero);
        }
    }
}

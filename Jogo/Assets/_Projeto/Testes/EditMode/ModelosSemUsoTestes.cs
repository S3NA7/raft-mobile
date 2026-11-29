using System.IO;
using Jogo.Ferramentas;
using NUnit.Framework;
using UnityEngine;

namespace Jogo.Testes
{
    public class ModelosSemUsoTestes
    {
        [Test]
        public void TodoModeloSemDependenteTemReservaOuExclusaoNoCatalogo()
        {
            string catalogo = Path.GetFullPath(Path.Combine(Application.dataPath, "../../Arte/Fontes/Pacotes/USO-DOS-MODELOS.md"));
            Assert.That(File.Exists(catalogo), Is.True,
                "Catálogo ausente: " + catalogo + ". O Claude deve criar a tabela Pacote | modelo | usado/reservado/fora | destino.");
            ImportarPacotesKayKit.ListarModelosSemUso();
            string[] pendentes = ImportarPacotesKayKit.ObterModelosSemDestino(catalogo);
            Assert.That(pendentes, Is.Empty,
                "FBX sem uso e sem reserva/exclusão com destino no catálogo:\n" + string.Join("\n", pendentes)
                + "\nRelatório completo: Jogo/Logs/modelos-sem-uso.txt. A prancha de inspeção não conta como uso no jogo.");
        }
    }
}

using System;

namespace Dolina.Vozidla
{
    /// Svetlá, ktoré sa zapínajú každé zvlášť.
    [Flags] public enum Svetlo { Nic = 0, Stretavacie = 1, Dialkove = 2, Rampa = 4, Majak = 8, Vystrazne = 16 }
}

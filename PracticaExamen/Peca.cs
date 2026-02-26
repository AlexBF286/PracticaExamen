using System;

namespace PracticaExamen
{
    public class Peca
    {
        public string Tipus { get; set; }
        public DateTime Data { get; set; }

        public Peca(string tipus)
        {
            Tipus = tipus;
            Data = DateTime.Now;
        }
    }
}
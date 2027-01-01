using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.Serialization.Formatters.Binary;
using System.Text;
using System.Threading.Tasks;

namespace Deljeni
{
    public  class Serijalizacija
    {
        public static byte[] Serijalizuj(object objekat)
        {
            byte[] dataBuffer;

            using (MemoryStream ms = new MemoryStream())
            {
                BinaryFormatter bf = new BinaryFormatter();

                bf.Serialize(ms, objekat);

                dataBuffer = ms.ToArray();
            }

            return dataBuffer;
        }

        public static object Deserijalizuj(byte[] dataBuffer)
        {
            object objekat;

            using (MemoryStream ms = new MemoryStream(dataBuffer))
            {
                BinaryFormatter bf = new BinaryFormatter();

                objekat = bf.Deserialize(ms);
            }

            return objekat;
        }
    }
}

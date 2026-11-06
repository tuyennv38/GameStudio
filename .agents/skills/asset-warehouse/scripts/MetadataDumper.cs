using System;
using System.IO;
using System.Text;
using System.Collections.Generic;

public static class MetadataDumper {
    private static string GetString(byte[] bytes, int strOffset, int strSize, int offset) {
        if (offset < 0 || offset >= strSize) return "";
        int start = strOffset + offset;
        int end = start;
        while (end < strOffset + strSize && bytes[end] != 0) end++;
        return Encoding.UTF8.GetString(bytes, start, end - start);
    }

    public static void Extract(string metadataPath, string outputCsPath, string outputStringsPath, string outputAssembliesJson) {
        byte[] bytes = File.ReadAllBytes(metadataPath);
        int strOffset = BitConverter.ToInt32(bytes, 6 * 4);
        int strSize   = BitConverter.ToInt32(bytes, 7 * 4);

        // 1. Export String Literals
        int strLitOffset = BitConverter.ToInt32(bytes, 2 * 4);
        int strLitSize   = BitConverter.ToInt32(bytes, 3 * 4);
        int strLitCount  = strLitSize / 8;
        int strLitDataOffset = BitConverter.ToInt32(bytes, 4 * 4);
        int strLitDataSize   = BitConverter.ToInt32(bytes, 5 * 4);

        using (StreamWriter swLit = new StreamWriter(outputStringsPath, false, Encoding.UTF8)) {
            for (int i = 0; i < strLitCount; i++) {
                int baseDesc = strLitOffset + (i * 8);
                int length   = BitConverter.ToInt32(bytes, baseDesc);
                int dataOff  = BitConverter.ToInt32(bytes, baseDesc + 4);
                if (length > 0 && dataOff >= 0 && (dataOff + length) <= strLitDataSize) {
                    string s = Encoding.UTF8.GetString(bytes, strLitDataOffset + dataOff, length);
                    s = s.Replace("\r", "\\r").Replace("\n", "\\n");
                    swLit.WriteLine(string.Format("[Literal_{0:D5}] \"{1}\"", i, s));
                }
            }
        }

        // 2. Export Assemblies & Types to dump.cs
        int typeDefOffset = BitConverter.ToInt32(bytes, 40 * 4);
        int fieldsOffset  = BitConverter.ToInt32(bytes, 24 * 4);
        int methodsOffset = BitConverter.ToInt32(bytes, 12 * 4);
        int imagesOffset  = BitConverter.ToInt32(bytes, 42 * 4);
        int imagesSize    = BitConverter.ToInt32(bytes, 43 * 4);
        int imgCount      = imagesSize / 40;

        StringBuilder assembliesInfo = new StringBuilder();
        assembliesInfo.AppendLine("[");

        using (StreamWriter sw = new StreamWriter(outputCsPath, false, Encoding.UTF8)) {
            sw.WriteLine("// ============================================================================");
            sw.WriteLine("// IL2CPP Metadata Dump generated from global-metadata.dat (Version 31)");
            sw.WriteLine("// Note: libil2cpp.so was missing from base APK split. RVA addresses omitted.");
            sw.WriteLine("// Total Assemblies: " + imgCount);
            sw.WriteLine("// ============================================================================\n");

            for (int img = 0; img < imgCount; img++) {
                int imgBase    = imagesOffset + (img * 40);
                string imgName = GetString(bytes, strOffset, strSize, BitConverter.ToInt32(bytes, imgBase));
                int typeStart  = BitConverter.ToInt32(bytes, imgBase + 8);
                int typeCount  = BitConverter.ToInt32(bytes, imgBase + 12);

                if (img > 0) assembliesInfo.AppendLine(",");
                assembliesInfo.Append(string.Format("  {{ \"name\": \"{0}\", \"typeStart\": {1}, \"typeCount\": {2} }}", imgName, typeStart, typeCount));

                sw.WriteLine("// ============================================================================");
                sw.WriteLine(string.Format("// Image {0}: {1} - {2} types", img, imgName, typeCount));
                sw.WriteLine("// ============================================================================\n");

                for (int t = typeStart; t < typeStart + typeCount; t++) {
                    int tBase = typeDefOffset + (t * 88);
                    string typeName = GetString(bytes, strOffset, strSize, BitConverter.ToInt32(bytes, tBase));
                    string ns       = GetString(bytes, strOffset, strSize, BitConverter.ToInt32(bytes, tBase + 4));
                    int fieldStart  = BitConverter.ToInt32(bytes, tBase + 32);
                    int methodStart = BitConverter.ToInt32(bytes, tBase + 36);
                    int methodCount = BitConverter.ToUInt16(bytes, tBase + 72);
                    int fieldCount  = BitConverter.ToUInt16(bytes, tBase + 74);

                    sw.WriteLine(string.Format("// Namespace: {0}", ns));
                    sw.WriteLine(string.Format("public class {0} // TypeDefIndex: {1}", typeName, t));
                    sw.WriteLine("{");

                    if (fieldStart >= 0 && fieldCount > 0) {
                        sw.WriteLine("\t// Fields");
                        for (int f = 0; f < fieldCount; f++) {
                            int fBase = fieldsOffset + ((fieldStart + f) * 12);
                            string fName = GetString(bytes, strOffset, strSize, BitConverter.ToInt32(bytes, fBase));
                            sw.WriteLine(string.Format("\tpublic object {0}; // FieldDefIndex: {1}", fName, fieldStart + f));
                        }
                    }

                    if (methodStart >= 0 && methodCount > 0) {
                        sw.WriteLine("\t// Methods");
                        for (int m = 0; m < methodCount; m++) {
                            int mBase = methodsOffset + ((methodStart + m) * 36);
                            string mName = GetString(bytes, strOffset, strSize, BitConverter.ToInt32(bytes, mBase));
                            sw.WriteLine(string.Format("\tpublic void {0}(); // MethodDefIndex: {1}", mName, methodStart + m));
                        }
                    }

                    sw.WriteLine("}\n");
                }
            }
        }

        assembliesInfo.AppendLine("\n]");
        File.WriteAllText(outputAssembliesJson, assembliesInfo.ToString(), Encoding.UTF8);
    }
}

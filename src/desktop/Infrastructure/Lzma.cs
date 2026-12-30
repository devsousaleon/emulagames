namespace EmulaGames.Infrastructure;

// Reverses the .lzma format, which Windows does not offer to applications. The output is also the dictionary.
internal static class Lzma
{
    private const int HeaderSize = 13, StateCount = 12, PositionStates = 16;

    public static byte[] Decompress(byte[] input)
    {
        if (input.Length < HeaderSize + 5 || input[0] >= 9 * 5 * 5) throw new InvalidDataException();
        var size = BitConverter.ToInt64(input, 5);
        if (size is <= 0 or > 1L << 30) throw new InvalidDataException();
        try { return new Decoder(input, (int)size).Run(); }
        catch (IndexOutOfRangeException error) { throw new InvalidDataException(null, error); }
    }

    private static ushort[] Probabilities(int count)
    {
        var values = new ushort[count];
        for (var index = 0; index < count; index++) values[index] = 1024;
        return values;
    }

    private sealed class Lengths
    {
        private readonly ushort[] choice = Probabilities(2), low = Probabilities(PositionStates << 3), middle = Probabilities(PositionStates << 3), high = Probabilities(256);

        public int Read(Decoder decoder, int position)
        {
            if (decoder.Bit(choice, 0) == 0) return 2 + decoder.Tree(low, position << 3, 3);
            return decoder.Bit(choice, 1) == 0 ? 10 + decoder.Tree(middle, position << 3, 3) : 18 + decoder.Tree(high, 0, 8);
        }
    }

    private sealed class Decoder
    {
        private readonly byte[] input, output;
        private readonly int literalContext, literalPosition, positionMask;
        private int next = HeaderSize + 5;
        private uint range = uint.MaxValue, code;

        public Decoder(byte[] input, int size)
        {
            this.input = input;
            output = new byte[size];
            int properties = input[0];
            literalContext = properties % 9;
            literalPosition = properties / 9 % 5;
            positionMask = (1 << properties / 45) - 1;
            for (var index = 1; index < 5; index++) code = code << 8 | input[HeaderSize + index];
        }

        public int Bit(ushort[] probabilities, int index)
        {
            uint probability = probabilities[index];
            var bound = (range >> 11) * probability;
            int bit;
            if (code < bound)
            {
                range = bound;
                probabilities[index] = (ushort)(probability + (2048 - probability >> 5));
                bit = 0;
            }
            else
            {
                range -= bound;
                code -= bound;
                probabilities[index] = (ushort)(probability - (probability >> 5));
                bit = 1;
            }
            if (range < 1 << 24)
            {
                range <<= 8;
                code = code << 8 | input[next++];
            }
            return bit;
        }

        public int Tree(ushort[] probabilities, int start, int bits)
        {
            var node = 1;
            for (var count = 0; count < bits; count++) node = node << 1 | Bit(probabilities, start + node);
            return node - (1 << bits);
        }

        private int ReverseTree(ushort[] probabilities, int start, int bits)
        {
            int node = 1, value = 0;
            for (var count = 0; count < bits; count++)
            {
                var bit = Bit(probabilities, start + node);
                node = node << 1 | bit;
                value |= bit << count;
            }
            return value;
        }

        private int Direct(int bits)
        {
            var value = 0;
            for (; bits > 0; bits--)
            {
                range >>= 1;
                var bit = code >= range ? 1 : 0;
                if (bit == 1) code -= range;
                value = value << 1 | bit;
                if (range >= 1 << 24) continue;
                range <<= 8;
                code = code << 8 | input[next++];
            }
            return value;
        }

        public byte[] Run()
        {
            ushort[] literals = Probabilities(0x300 << literalContext + literalPosition), match = Probabilities(StateCount * PositionStates),
                repeat = Probabilities(StateCount), repeat0 = Probabilities(StateCount), repeat0Long = Probabilities(StateCount * PositionStates),
                repeat1 = Probabilities(StateCount), repeat2 = Probabilities(StateCount), slots = Probabilities(4 << 6), special = Probabilities(128), align = Probabilities(16);
            Lengths matchLengths = new(), repeatLengths = new();
            // Distances are stored without the 1 that is always added.
            int position = 0, state = 0, distance0 = 0, distance1 = 0, distance2 = 0, distance3 = 0;
            while (position < output.Length)
            {
                var low = position & positionMask;
                if (Bit(match, state * PositionStates + low) == 0)
                {
                    int previous = position > 0 ? output[position - 1] : 0;
                    var start = 0x300 * (((position & (1 << literalPosition) - 1) << literalContext) + (previous >> 8 - literalContext));
                    var symbol = 1;
                    if (state >= 7)
                    {
                        int expected = output[position - distance0 - 1];
                        while (symbol < 0x100)
                        {
                            var expectedBit = expected >> 7 & 1;
                            expected <<= 1;
                            var bit = Bit(literals, start + (1 + expectedBit << 8) + symbol);
                            symbol = symbol << 1 | bit;
                            if (bit != expectedBit) break;
                        }
                    }
                    while (symbol < 0x100) symbol = symbol << 1 | Bit(literals, start + symbol);
                    output[position++] = (byte)symbol;
                    state = state < 4 ? 0 : state < 10 ? state - 3 : state - 6;
                    continue;
                }

                int length;
                if (Bit(repeat, state) == 0)
                {
                    (distance3, distance2, distance1) = (distance2, distance1, distance0);
                    length = matchLengths.Read(this, low);
                    state = state < 7 ? 7 : 10;
                    var slot = Tree(slots, Math.Min(length - 2, 3) << 6, 6);
                    distance0 = slot;
                    if (slot >= 4)
                    {
                        var bits = (slot >> 1) - 1;
                        distance0 = (2 | slot & 1) << bits;
                        distance0 += slot < 14 ? ReverseTree(special, distance0 - slot, bits) : (Direct(bits - 4) << 4) + ReverseTree(align, 0, 4);
                    }
                }
                else
                {
                    if (Bit(repeat0, state) == 0)
                    {
                        if (Bit(repeat0Long, state * PositionStates + low) == 0)
                        {
                            state = state < 7 ? 9 : 11;
                            output[position] = output[position - distance0 - 1];
                            position++;
                            continue;
                        }
                    }
                    else if (Bit(repeat1, state) == 0) (distance0, distance1) = (distance1, distance0);
                    else if (Bit(repeat2, state) == 0) (distance0, distance1, distance2) = (distance2, distance0, distance1);
                    else (distance0, distance1, distance2, distance3) = (distance3, distance0, distance1, distance2);
                    length = repeatLengths.Read(this, low);
                    state = state < 7 ? 8 : 11;
                }

                var source = position - distance0 - 1;
                // This also refuses the mark of the end before the expected size.
                if (distance0 < 0 || source < 0 || length > output.Length - position) throw new InvalidDataException();
                for (; length > 0; length--) output[position++] = output[source++];
            }
            return output;
        }
    }
}

using System;

namespace WaifuTron.SIMPLETRON
{
    // The Simpletron virtual machine (Deitel & Deitel): 100 words of memory, an accumulator
    // and an instruction counter. No UI in here - SimpletronScene.cs drives it.
    internal sealed class SimpletronMachine
    {
        public const int MemorySize = 100;
        public const int MaxWord = 9999;
        public const int MinWord = -9999;

        public const int OpRead = 10, OpWrite = 11;
        public const int OpLoad = 20, OpStore = 21;
        public const int OpAdd = 30, OpSubtract = 31, OpDivide = 32, OpMultiply = 33;
        public const int OpBranch = 40, OpBranchNeg = 41, OpBranchZero = 42, OpHalt = 43;

        public enum State { Idle, Ready, WaitingInput, Halted, Error }

        public int[] Memory { get; } = new int[MemorySize];
        public int Accumulator { get; private set; }
        public int InstructionCounter { get; private set; }
        public int InstructionRegister { get; private set; }
        public int OperationCode { get; private set; }
        public int Operand { get; private set; }
        public int PendingReadAddress { get; private set; }
        public State Status { get; private set; } = State.Idle;

        public event Action<string>? Output;    // a WRITE instruction printed this word
        public event Action<string>? Message;   // "*** ... ***" system messages

        public static string Format(int w) => (w < 0 ? "-" : "+") + Math.Abs(w).ToString("0000");

        public void Reset()
        {
            Array.Clear(Memory, 0, Memory.Length);
            Accumulator = 0;
            InstructionCounter = 0;
            InstructionRegister = 0;
            OperationCode = 0;
            Operand = 0;
            PendingReadAddress = 0;
            Status = State.Idle;
        }

        // Clears the machine and puts the program in memory starting at 00
        public void LoadProgram(int[] words)
        {
            Reset();
            Array.Copy(words, Memory, Math.Min(words.Length, MemorySize));
            Status = State.Ready;
        }

        // Executes ONE instruction
        public void Step()
        {
            if (Status != State.Ready) return;

            if (InstructionCounter < 0 || InstructionCounter >= MemorySize)
            {
                Fail("Instruction counter out of range");
                return;
            }

            int at = InstructionCounter;
            InstructionRegister = Memory[at];
            InstructionCounter++;

            if (InstructionRegister < 0)
            {
                Fail($"Invalid instruction at {at:00}");
                return;
            }

            OperationCode = InstructionRegister / 100;
            Operand = InstructionRegister % 100;

            switch (OperationCode)
            {
                case OpRead:
                    PendingReadAddress = Operand;
                    Status = State.WaitingInput;
                    break;
                case OpWrite:
                    Output?.Invoke(Format(Memory[Operand]));
                    break;
                case OpLoad:
                    Accumulator = Memory[Operand];
                    break;
                case OpStore:
                    Memory[Operand] = Accumulator;
                    break;
                case OpAdd:
                    SetAccumulator((long)Accumulator + Memory[Operand]);
                    break;
                case OpSubtract:
                    SetAccumulator((long)Accumulator - Memory[Operand]);
                    break;
                case OpMultiply:
                    SetAccumulator((long)Accumulator * Memory[Operand]);
                    break;
                case OpDivide:
                    if (Memory[Operand] == 0) Fail("Attempt to divide by zero");
                    else SetAccumulator(Accumulator / Memory[Operand]);
                    break;
                case OpBranch:
                    InstructionCounter = Operand;
                    break;
                case OpBranchNeg:
                    if (Accumulator < 0) InstructionCounter = Operand;
                    break;
                case OpBranchZero:
                    if (Accumulator == 0) InstructionCounter = Operand;
                    break;
                case OpHalt:
                    Status = State.Halted;
                    Message?.Invoke("*** Simpletron execution terminated ***");
                    break;
                default:
                    Fail($"Invalid operation code {OperationCode:00} at {at:00}");
                    break;
            }
        }

        // Gives the machine the number it asked for with READ
        public bool ProvideInput(int value)
        {
            if (Status != State.WaitingInput) return false;
            if (value < MinWord || value > MaxWord) return false;
            Memory[PendingReadAddress] = value;
            Status = State.Ready;
            return true;
        }

        private void SetAccumulator(long v)
        {
            if (v > MaxWord || v < MinWord) Fail("Accumulator overflow");
            else Accumulator = (int)v;
        }

        private void Fail(string reason)
        {
            Status = State.Error;
            Message?.Invoke("*** " + reason + " ***");
            Message?.Invoke("*** Simpletron execution abnormally terminated ***");
        }
    }
}

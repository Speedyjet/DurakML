namespace DurakML;

/// <summary>
/// Simple feedforward neural network implementation in pure C#.
/// Suitable for policy networks in game AI.
/// </summary>
public class NeuralNetwork
{
    private List<Layer> _layers;
    public int InputSize { get; }
    public int OutputSize { get; }
    private Random _random;

    public NeuralNetwork(int inputSize, int[] hiddenSizes, int outputSize, int seed = 0)
    {
        InputSize = inputSize;
        OutputSize = outputSize;
        _random = seed == 0 ? new Random() : new Random(seed);
        _layers = new List<Layer>();

        // Build layers: input -> hidden layers -> output
        int prevSize = inputSize;
        foreach (int hiddenSize in hiddenSizes)
        {
            _layers.Add(new Layer(prevSize, hiddenSize, ActivationType.ReLU, _random));
            prevSize = hiddenSize;
        }

        // Output layer with softmax
        _layers.Add(new Layer(prevSize, outputSize, ActivationType.Linear, _random));
    }

    /// <summary>
    /// Forward pass through the network.
    /// </summary>
    public double[] Forward(double[] input)
    {
        double[] current = input;

        for (int i = 0; i < _layers.Count - 1; i++)
        {
            current = _layers[i].Forward(current);
        }

        // Output layer
        var output = _layers[^1].Forward(current);
        
        // Apply softmax to output
        return Softmax(output);
    }

    /// <summary>
    /// Backward pass and weight updates (simplified SGD).
    /// </summary>
    public void Backward(double[] input, double[] targetOutput, double learningRate)
    {
        // Forward pass to get all activations
        var activations = new List<double[]> { input };
        double[] current = input;

        for (int i = 0; i < _layers.Count; i++)
        {
            current = _layers[i].Forward(current);
            activations.Add(current);
        }

        // Compute output error
        var output = activations[^1];
        var delta = new double[output.Length];
        for (int i = 0; i < output.Length; i++)
        {
            delta[i] = output[i] - targetOutput[i]; // Cross-entropy derivative
        }

        // Backpropagate error
        for (int i = _layers.Count - 1; i >= 0; i--)
        {
            var layerInput = activations[i];
            delta = _layers[i].Backward(layerInput, delta, learningRate);
        }
    }

    /// <summary>
    /// Softmax activation function for output layer.
    /// </summary>
    private double[] Softmax(double[] input)
    {
        // Numerical stability: subtract max
        double max = input.Max();
        var exp = input.Select(x => Math.Exp(x - max)).ToArray();
        double sum = exp.Sum();

        return exp.Select(x => x / sum).ToArray();
    }

    /// <summary>
    /// Save network weights to file.
    /// </summary>
    public void Save(string filename)
    {
        using var writer = new System.IO.BinaryWriter(System.IO.File.Create(filename));
        writer.Write(InputSize);
        writer.Write(OutputSize);
        writer.Write(_layers.Count);

        foreach (var layer in _layers)
        {
            layer.Save(writer);
        }
    }

    /// <summary>
    /// Load network weights from file.
    /// </summary>
    public static NeuralNetwork Load(string filename)
    {
        using var reader = new System.IO.BinaryReader(System.IO.File.OpenRead(filename));
        int inputSize = reader.ReadInt32();
        int outputSize = reader.ReadInt32();
        int layerCount = reader.ReadInt32();

        var network = new NeuralNetwork(inputSize, Array.Empty<int>(), outputSize);
        network._layers.Clear();

        for (int i = 0; i < layerCount; i++)
        {
            network._layers.Add(Layer.Load(reader));
        }

        return network;
    }

    /// <summary>
    /// Clone the network (for evaluation copies).
    /// </summary>
    public NeuralNetwork Clone()
    {
        var clone = new NeuralNetwork(InputSize, Array.Empty<int>(), OutputSize);
        clone._layers.Clear();

        foreach (var layer in _layers)
        {
            clone._layers.Add(layer.Clone());
        }

        return clone;
    }
}

/// <summary>
/// Single fully connected layer in the network.
/// </summary>
public class Layer
{
    private double[,] _weights;      // [input_size, output_size]
    private double[] _biases;         // [output_size]
    private double[,] _weightGradients;
    private double[] _biasGradients;
    private ActivationType _activation;
    private Random _random;

    public int InputSize { get; }
    public int OutputSize { get; }

    public Layer(int inputSize, int outputSize, ActivationType activation, Random random)
    {
        InputSize = inputSize;
        OutputSize = outputSize;
        _activation = activation;
        _random = random;

        // Initialize weights with Xavier/He initialization
        double limit = Math.Sqrt(6.0 / (inputSize + outputSize));
        _weights = new double[inputSize, outputSize];
        _biases = new double[outputSize];
        _weightGradients = new double[inputSize, outputSize];
        _biasGradients = new double[outputSize];

        for (int i = 0; i < inputSize; i++)
        {
            for (int j = 0; j < outputSize; j++)
            {
                _weights[i, j] = (_random.NextDouble() - 0.5) * 2 * limit;
            }
        }

        for (int i = 0; i < outputSize; i++)
        {
            _biases[i] = 0;
        }
    }

    public double[] Forward(double[] input)
    {
        var output = new double[OutputSize];

        // Matrix multiplication: output = input @ weights + biases
        for (int j = 0; j < OutputSize; j++)
        {
            output[j] = _biases[j];
            for (int i = 0; i < InputSize; i++)
            {
                output[j] += input[i] * _weights[i, j];
            }
        }

        // Apply activation function
        return ApplyActivation(output);
    }

    public double[] Backward(double[] input, double[] delta, double learningRate)
    {
        // Compute weight gradients
        for (int i = 0; i < InputSize; i++)
        {
            for (int j = 0; j < OutputSize; j++)
            {
                _weightGradients[i, j] = input[i] * delta[j];
            }
        }

        // Compute bias gradients
        for (int j = 0; j < OutputSize; j++)
        {
            _biasGradients[j] = delta[j];
        }

        // Update weights and biases
        for (int i = 0; i < InputSize; i++)
        {
            for (int j = 0; j < OutputSize; j++)
            {
                _weights[i, j] -= learningRate * _weightGradients[i, j];
            }
        }

        for (int j = 0; j < OutputSize; j++)
        {
            _biases[j] -= learningRate * _biasGradients[j];
        }

        // Compute delta for previous layer
        var prevDelta = new double[InputSize];
        for (int i = 0; i < InputSize; i++)
        {
            prevDelta[i] = 0;
            for (int j = 0; j < OutputSize; j++)
            {
                prevDelta[i] += delta[j] * _weights[i, j];
            }
        }

        return prevDelta;
    }

    private double[] ApplyActivation(double[] input)
    {
        return _activation switch
        {
            ActivationType.ReLU => input.Select(x => Math.Max(0, x)).ToArray(),
            ActivationType.Sigmoid => input.Select(x => 1.0 / (1.0 + Math.Exp(-x))).ToArray(),
            ActivationType.Linear => input,
            _ => input
        };
    }

    public void Save(System.IO.BinaryWriter writer)
    {
        writer.Write(InputSize);
        writer.Write(OutputSize);
        writer.Write((int)_activation);

        for (int i = 0; i < InputSize; i++)
        {
            for (int j = 0; j < OutputSize; j++)
            {
                writer.Write(_weights[i, j]);
            }
        }

        for (int i = 0; i < OutputSize; i++)
        {
            writer.Write(_biases[i]);
        }
    }

    public static Layer Load(System.IO.BinaryReader reader)
    {
        int inputSize = reader.ReadInt32();
        int outputSize = reader.ReadInt32();
        var activation = (ActivationType)reader.ReadInt32();

        var layer = new Layer(inputSize, outputSize, activation, new Random());

        for (int i = 0; i < inputSize; i++)
        {
            for (int j = 0; j < outputSize; j++)
            {
                layer._weights[i, j] = reader.ReadDouble();
            }
        }

        for (int i = 0; i < outputSize; i++)
        {
            layer._biases[i] = reader.ReadDouble();
        }

        return layer;
    }

    public Layer Clone()
    {
        var clone = new Layer(InputSize, OutputSize, _activation, _random);
        System.Buffer.BlockCopy(_weights, 0, clone._weights, 0, _weights.Length * sizeof(double));
        System.Buffer.BlockCopy(_biases, 0, clone._biases, 0, _biases.Length * sizeof(double));
        return clone;
    }
}

public enum ActivationType
{
    ReLU = 0,
    Sigmoid = 1,
    Linear = 2,
    Tanh = 3
}

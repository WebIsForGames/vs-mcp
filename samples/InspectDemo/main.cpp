#include <windows.h>

#include <cstdio>
#include <cstring>
#include <map>
#include <memory>
#include <optional>
#include <string>
#include <vector>

// Each scenario gives the debugger something to read. Pass the scenario name as the command argument.

enum class Color { Red, Green, Blue };

struct Point
{
    int x;
    int y;
};

struct Shape
{
    const char* name;
    Point origin;
    Color color;
};

// Called only from debugger expressions, to see whether evaluating them has side effects.
int g_calls = 0;

int CountCall()
{
    return ++g_calls;
}

int SleepCall(int milliseconds)
{
    Sleep(milliseconds);
    return milliseconds;
}

static void WriteOutput()
{
    std::printf("InspectDemo: stdout line\n");
    OutputDebugStringA("InspectDemo: first line\n");
    OutputDebugStringA("InspectDemo: two\r\nlines\n");
    OutputDebugStringA("InspectDemo: no newline");
    OutputDebugStringA("InspectDemo: UTF-8 кириллица\n");
    OutputDebugStringW(L"InspectDemo: UTF-16 кириллица\n");
    __debugbreak();

    for (int i = 1; i <= 10000; ++i)
    {
        char line[64];
        std::snprintf(line, sizeof line, "InspectDemo: line %d\n", i);
        OutputDebugStringA(line);
    }
    __debugbreak();

    for (int i = 1; i <= 10; ++i)
    {
        char line[64];
        std::snprintf(line, sizeof line, "InspectDemo: tick %d\n", i);
        OutputDebugStringA(line);
        Sleep(300);
    }
}

static int Inspect(int count, const std::string& label, Shape* shape)
{
    int number = 42;
    double ratio = 0.75;
    bool ready = true;
    Color color = Color::Green;
    int* nothing = nullptr;
    int* pointer = &number;
    int array[4] = {1, 2, 3, 4};
    Shape local = {"square", {3, 4}, Color::Blue};
    std::string shortText = "short";
    std::string longText(300, 'x');
    std::wstring wide = L"кириллица";
    std::vector<int> empty;
    std::vector<int> three = {1, 2, 3};
    std::vector<int> many(10000, 7);
    std::map<std::string, int> names = {{"one", 1}, {"two", 2}};
    auto owned = std::make_unique<Point>(Point{5, 6});
    std::optional<int> maybe = 9;
    std::optional<int> none;
    int uninitialized;
    {
        int inner = count * 2;
        __debugbreak();
        number += inner;
    }

    uninitialized = number;
    return uninitialized + shape->origin.x + static_cast<int>(label.size());
}

static int RunValues()
{
    Shape shape = {"circle", {1, 2}, Color::Red};
    std::string label = "values";
    int result = Inspect(3, label, &shape);
    return result;
}

// The same loop twice: only the second copy is compiled without optimization, to compare them in Release.
static int Sum(const int* values, int count)
{
    int total = 0;
    for (int i = 0; i < count; ++i)
    {
        total += values[i] * (i + 1);
    }

    return total;
}

#pragma optimize("", off)
static int SumUnoptimized(const int* values, int count)
{
    int total = 0;
    for (int i = 0; i < count; ++i)
    {
        total += values[i] * (i + 1);
    }

    return total;
}
#pragma optimize("", on)

int main(int argc, char** argv)
{
    const char* scenario = argc > 1 ? argv[1] : "";
    if (strcmp(scenario, "output") == 0)
    {
        WriteOutput();
    }
    else if (strcmp(scenario, "values") == 0)
    {
        std::printf("%d\n", RunValues());
    }
    else if (strcmp(scenario, "optimize") == 0)
    {
        // The count comes from argc, or the compiler folds Sum into a constant.
        int values[] = {argc, 2, 3, 4, 5};
        std::printf("%d %d\n", Sum(values, argc + 3), SumUnoptimized(values, argc + 3));
    }
    else
    {
        std::printf("Usage: InspectDemo output|values|optimize\n");
        return 1;
    }

    std::printf("%s: done\n", scenario);
    return 0;
}

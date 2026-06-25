namespace ROMerator.Data.Repositories;

public interface IGlobalOptionsRepository
{
    string? GetOptionsJson();

    void SaveOptionsJson(string optionsJson);
}

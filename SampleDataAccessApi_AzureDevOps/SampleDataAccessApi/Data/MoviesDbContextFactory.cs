using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace SampleDataAccessApi.Data;


//----------------------------------
// This class is here because when we run the EF Tools from the pipeline it try to find Keys locally, that normally are stored in the environment variables in the container.
// This class will avoid that the EF Tools use Program.cs
//-------------------------------------------- 
public class MoviesDbContextFactory : IDesignTimeDbContextFactory<MoviesDbContext>
{
    public MoviesDbContext CreateDbContext(string[] args)
    {
        var optionsBuilder = new DbContextOptionsBuilder<MoviesDbContext>();
        // The connectionstring can be a dummy value. 
        //This class needs to be placed in the same folder as the MoviesDataContext.
        optionsBuilder.UseSqlServer("Server=localhost;Database=Movies;User Id=sa;Password=YourPassword;TrustServerCertificate=True");
        return new MoviesDbContext(optionsBuilder.Options);
    }
}   
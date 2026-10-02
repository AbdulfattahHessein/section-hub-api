namespace Domain.Common.Exceptions;

public class DbEntityRecordNotFoundException(string message) : Exception(message);

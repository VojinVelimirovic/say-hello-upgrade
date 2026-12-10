import { GrSubtract } from 'react-icons/gr';
import { useAllUsers } from '../user/hooks/useAllUsers';
import { useChat } from '../../context/UserContext';
import AddIcon from '../../ui/AddIcon';

function AddFriend() {
  const { showUsers, activeView, setActiveView, setUsersToShow } = useChat();
  const { mutate, AllUsers } = useAllUsers();

  const handleClick = () => {
    if (activeView === "allUsers") {
      setActiveView("chats");
      return;
    }
    mutate();
    setUsersToShow(AllUsers);
    setActiveView("allUsers");
  };

  return (
    <div className="flex justify-between mt-5 mx-10">
      <p className="text-3xl font-semibold">Chats</p>
      {showUsers ? (
        <GrSubtract title="Back to chats" className="text-3xl" onClick={handleClick} />
      ) : (
        <AddIcon size="lg" title="Start a new chat" handleOnClick={handleClick} />
      )}
    </div>
  );
}

export default AddFriend
